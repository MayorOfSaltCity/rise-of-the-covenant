using System.Collections.Generic;
using UnityEngine;

namespace Covenant.Weathering
{
    /// <summary>Diffuse one-bounce transport: radial, occlusion-tested geometry gather, then relit by the current key.
    /// This is a CPU raycast bake, not GPU ray-traced global illumination or emissive light actors.</summary>
    public static class SurfaceBounceTransport
    {
        public const float CellSize=6f, Radius=16f;
        static readonly Vector3[] Keys={
            new Vector3(.7071f,.7071f,0),new Vector3(0,.7071f,.7071f),
            new Vector3(-.7071f,.7071f,0),new Vector3(0,.7071f,-.7071f)
        };
        public static float RadialWeight(float distance)
        {
            float t=Mathf.Clamp01(1-distance/Radius);
            return t*t/(1+distance*distance*.035f);
        }
        static float Reflectance(RaycastHit hit)
        {
            if(hit.collider is TerrainCollider)return .34f;
            var renderer=hit.collider.GetComponentInParent<Renderer>();
            var mat=renderer==null?null:renderer.sharedMaterial;
            if(mat==null)return .36f;
            Color tint=mat.HasProperty("_Color")?mat.color:mat.HasProperty("_BaseColor")?mat.GetColor("_BaseColor"):Color.gray;
            // Conservative diffuse albedo proxy for texture-backed, often non-readable materials.
            float rho=Mathf.Clamp(tint.grayscale*.60f,.10f,.63f);
            if(mat.name.Contains("basalt")||mat.name.Contains("charred"))rho*=.56f;
            return rho;
        }
        public static bool TryGround(Terrain[] terrains,float x,float z,out float y)
        {
            foreach(var t in terrains)
            {
                if(t==null)continue;var origin=t.transform.position;var size=t.terrainData.size;
                if(x<origin.x||z<origin.z||x>=origin.x+size.x||z>=origin.z+size.z)continue;
                y=t.SampleHeight(new Vector3(x,0,z))+origin.y;
                return y>18.4f;
            }
            y=0;return false;
        }
        public static Color Sample(Transform root,Terrain[] terrains,float x,float z)
        {
            if(!TryGround(terrains,x,z,out float y))return Color.clear;
            Vector3 receiver=new Vector3(x,y+1.35f,z);
            Vector4 energy=Vector4.zero;
            // Rays fan around the receiver; each hit is a possible diffuse reflector.
            for(int i=0;i<12;i++)
            {
                float az=(i+.5f)*Mathf.PI*2/12;
                float down=i%3==0?-.50f:-.10f;
                Vector3 ray=new Vector3(Mathf.Cos(az),down,Mathf.Sin(az)).normalized;
                if(!Physics.Raycast(receiver,ray,out RaycastHit hit,Radius,~0,QueryTriggerInteraction.Ignore))continue;
                if(!hit.collider.transform.IsChildOf(root))continue;
                float facing=Mathf.Max(0,Vector3.Dot(hit.normal,-ray));
                float weight=RadialWeight(hit.distance)*Reflectance(hit)*facing;
                if(weight<.001f)continue;
                Vector3 origin=hit.point+hit.normal*.065f;
                for(int k=0;k<4;k++)
                {
                    float incoming=Mathf.Max(0,Vector3.Dot(hit.normal,Keys[k]));
                    if(incoming<=0)continue;
                    // A reflector that cannot see the incident light contributes no baked bounce.
                    if(Physics.Raycast(origin,Keys[k],out _,200f,~0,QueryTriggerInteraction.Ignore))continue;
                    energy[k]+=weight*incoming;
                }
            }
            return new Color(Mathf.Clamp01(energy.x*.48f),Mathf.Clamp01(energy.y*.48f),
                Mathf.Clamp01(energy.z*.48f),Mathf.Clamp01(energy.w*.48f));
        }
    }
    /// <summary>Loads an editor-generated bake, or progressively calculates local cells once when a bake is absent.
    /// No camera-dependent lamps. The baked transfer remains dark when the incident radiation is dark.</summary>
    public sealed class SurfaceBounceField : MonoBehaviour
    {
        const int Dim=32, MaxCached=8192;
        readonly Dictionary<Vector2Int,Color> cache=new();
        readonly List<Vector2Int> pending=new();
        readonly Color[] pixels=new Color[Dim*Dim];
        Terrain[] terrains;
        Texture2D local;
        Vector2Int origin=new(int.MinValue,int.MinValue);
        float nextUpload;
        bool dirty, baked;
        public bool UsingPersistentBake=>baked;
        public int CachedCellCount=>cache.Count;
        static int Map=Shader.PropertyToID("_CovenantBounceMap"), BoundsId=Shader.PropertyToID("_CovenantBounceBounds"),
            EnabledId=Shader.PropertyToID("_CovenantBounceEnabled");
        void Start()
        {
            terrains=GetComponentsInChildren<Terrain>(true);
            var atlas=Resources.Load<SurfaceBounceAtlas>("Covenant/SurfaceBounceAtlas");
            if(atlas!=null&&atlas.Valid)
            {
                Shader.SetGlobalTexture(Map,atlas.Transfer);
                Shader.SetGlobalVector(BoundsId,new Vector4(atlas.Origin.x,atlas.Origin.y,atlas.Width*atlas.CellSize,atlas.Height*atlas.CellSize));
                Shader.SetGlobalFloat(EnabledId,1);baked=true;return;
            }
            local=new Texture2D(Dim,Dim,TextureFormat.RGBA32,false,true){name="Calculated local surface bounce",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
            Shader.SetGlobalFloat(EnabledId,0);
        }
        void Update()
        {
            if(baked||local==null||Camera.main==null)return;
            float size=SurfaceBounceTransport.CellSize;
            Vector3 pos=Camera.main.transform.position;
            var centre=new Vector2Int(Mathf.FloorToInt(pos.x/size),Mathf.FloorToInt(pos.z/size));
            Vector2Int next=centre-Vector2Int.one*(Dim/2);
            if(origin.x==int.MinValue||Mathf.Max(Mathf.Abs(next.x-origin.x),Mathf.Abs(next.y-origin.y))>=4)
            {
                if(cache.Count>MaxCached)cache.Clear();
                origin=next;pending.Clear();
                for(int z=0;z<Dim;z++)for(int x=0;x<Dim;x++)
                {
                    var id=origin+new Vector2Int(x,z);int index=z*Dim+x;
                    if(cache.TryGetValue(id,out var value))pixels[index]=value;
                    else {pixels[index]=Color.clear;pending.Add(id);}
                }
                pending.Sort((a,b)=>(b-centre).sqrMagnitude.CompareTo((a-centre).sqrMagnitude));
                Shader.SetGlobalVector(BoundsId,new Vector4(origin.x*size,origin.y*size,Dim*size,Dim*size));
                local.SetPixels(pixels);local.Apply(false,false);
                Shader.SetGlobalTexture(Map,local);Shader.SetGlobalFloat(EnabledId,1);
            }
            // Fixed ray budget; progressively bake nearest geometry and reuse transfer as time/weather changes.
            int budget=QualitySettings.GetQualityLevel()<=1?2:8;
            for(int b=0;b<budget&&pending.Count>0;b++)
            {
                int last=pending.Count-1;var id=pending[last];pending.RemoveAt(last);
                var color=SurfaceBounceTransport.Sample(transform,terrains,(id.x+.5f)*size,(id.y+.5f)*size);
                cache[id]=color;pixels[(id.y-origin.y)*Dim+id.x-origin.x]=color;dirty=true;
            }
            if(dirty&&Time.unscaledTime>=nextUpload)
            {
                local.SetPixels(pixels);local.Apply(false,false);dirty=false;nextUpload=Time.unscaledTime+.15f;
            }
        }
        /// <summary>Call after permanent geometry edits to recalculate the runtime transfer.</summary>
        public void Invalidate()
        {
            if(baked)baked=false;
            cache.Clear();origin=new Vector2Int(int.MinValue,int.MinValue);
            if(local==null)local=new Texture2D(Dim,Dim,TextureFormat.RGBA32,false,true){wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
        }
        void OnDestroy()
        {
            Shader.SetGlobalFloat(EnabledId,0);
            if(local!=null)Destroy(local);
        }
    }
}
