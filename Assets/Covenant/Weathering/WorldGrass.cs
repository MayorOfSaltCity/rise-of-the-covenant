using System;
using System.Collections;
using System.Collections.Generic;
using Covenant.Performance;
using UnityEngine;
using UnityEngine.Rendering;

namespace Covenant.Weathering
{
    /// <summary>Deterministic folded blade geometry on grass-painted ground. No textures or particles.</summary>
    public sealed class WorldGrass : MonoBehaviour
    {
        const float Cell=8f;
        readonly Dictionary<Vector2Int,GameObject> chunks=new();
        readonly Dictionary<Vector2Int,int> chunkLods=new();
        readonly List<Vector2Int> pending=new();
        readonly List<Vector2Int> remove=new();
        readonly List<Vector3> vertices=new();
        readonly List<Vector2> uv=new();
        readonly List<Color32> colors=new();
        readonly List<int> indices=new();
        Terrain[] terrains;
        MobilePerformance performance;
        Material material;
        Vector2Int centre=new(int.MinValue,int.MinValue);
        PerformanceTier tier;
        bool ready;
        Coroutine building;
        public int ChunkCount=>chunks.Count;
        public int TriangleCount {get;private set;}
        void Start()
        {
            terrains=GetComponentsInChildren<Terrain>(true);
            performance=FindFirstObjectByType<MobilePerformance>();
            var shader=Resources.Load<Shader>("CovenantGrassBlades");
            if(shader==null||!shader.isSupported||terrains.Length==0)return;
            material=new Material(shader){name="Procedural physical grass"};
            ready=true;
        }
        PerformanceTier Tier()
        {
            string n=QualitySettings.names[QualitySettings.GetQualityLevel()];
            var cap=n=="Very Low"||n=="Low"?PerformanceTier.Low:n=="Medium"?PerformanceTier.Balanced:PerformanceTier.High;
            return performance==null?cap:WorldWearPolicy.EffectiveTier(cap,performance.Tier);
        }
        static int Radius(PerformanceTier t)=>t==PerformanceTier.Low?2:t==PerformanceTier.Balanced?3:4;
        static int Candidates(PerformanceTier t)=>t==PerformanceTier.Low?64:t==PerformanceTier.Balanced?144:240;
        int Lod(Vector2Int id){int d=(id-centre).sqrMagnitude;return d<=2?0:d<=8?1:2;}
        void Update()
        {
            if(!ready)return;
            var camera=Camera.main;if(camera==null)return;
            Vector3 at=camera.transform.position;
            var cell=new Vector2Int(Mathf.FloorToInt(at.x/Cell),Mathf.FloorToInt(at.z/Cell));
            var next=Tier();
            if(cell!=centre||next!=tier)
            {
                if(building!=null){StopCoroutine(building);building=null;}
                bool changeTier=next!=tier;
                centre=cell;tier=next;
                remove.Clear();
                foreach(var pair in chunks)
                    if(changeTier||Mathf.Max(Mathf.Abs(pair.Key.x-cell.x),Mathf.Abs(pair.Key.y-cell.y))>Radius(tier)||chunkLods[pair.Key]!=Lod(pair.Key))remove.Add(pair.Key);
                foreach(var id in remove)Remove(id);
                pending.Clear();
                int r=Radius(tier);
                for(int z=-r;z<=r;z++)for(int x=-r;x<=r;x++)
                {
                    var id=cell+new Vector2Int(x,z);
                    if(x*x+z*z<=r*r+1&&!chunks.ContainsKey(id))pending.Add(id);
                }
                pending.Sort((a,b)=>(a-cell).sqrMagnitude.CompareTo((b-cell).sqrMagnitude));
            }
            // Never rebuild the whole lawn in a single frame.
            if(building==null&&pending.Count>0)
            {
                var id=pending[0];pending.RemoveAt(0);building=StartCoroutine(Build(id));
            }
        }
        sealed class SurfaceWindow
        {
            public Terrain terrain;
            public int x,z,grass,paving,soil,ash;
            public float[,,] masks;
        }
        List<SurfaceWindow> Windows(Vector2Int cell)
        {
            var result=new List<SurfaceWindow>();
            float x=cell.x*Cell,z=cell.y*Cell;
            foreach(var t in terrains)
            {
                if(t==null||!t.isActiveAndEnabled)continue;
                var d=t.terrainData;var p=t.transform.position;var size=d.size;
                if(x+Cell<=p.x||z+Cell<=p.z||x>=p.x+size.x||z>=p.z+size.z)continue;
                int ax=Mathf.Clamp(Mathf.FloorToInt((x-p.x)/size.x*d.alphamapWidth),0,d.alphamapWidth-1);
                int az=Mathf.Clamp(Mathf.FloorToInt((z-p.z)/size.z*d.alphamapHeight),0,d.alphamapHeight-1);
                int bx=Mathf.Clamp(Mathf.FloorToInt((x+Cell-p.x)/size.x*d.alphamapWidth),ax,d.alphamapWidth-1);
                int bz=Mathf.Clamp(Mathf.FloorToInt((z+Cell-p.z)/size.z*d.alphamapHeight),az,d.alphamapHeight-1);
                var w=new SurfaceWindow{terrain=t,x=ax,z=az,grass=-1,paving=-1,soil=-1,ash=-1,masks=d.GetAlphamaps(ax,az,bx-ax+1,bz-az+1)};
                var layers=d.terrainLayers;
                for(int i=0;i<layers.Length;i++)
                {
                    var layer=layers[i];if(layer==null)continue;
                    switch(layer.name){case "grass":w.grass=i;break;case "paving":w.paving=i;break;case "soil":case "dirt":w.soil=i;break;case "ash":w.ash=i;break;}
                }
                if(w.grass>=0)result.Add(w);
            }
            return result;
        }
        bool Ground(List<SurfaceWindow> windows,float x,float z,out Vector3 root,out float density)
        {
            foreach(var w in windows)
            {
                var t=w.terrain;var p=t.transform.position;var d=t.terrainData;var s=d.size;
                float u=(x-p.x)/s.x,v=(z-p.z)/s.z;
                if(u<0||v<0||u>=1||v>=1)continue;
                int i=Mathf.Clamp(Mathf.FloorToInt(u*d.alphamapWidth)-w.x,0,w.masks.GetLength(1)-1);
                int j=Mathf.Clamp(Mathf.FloorToInt(v*d.alphamapHeight)-w.z,0,w.masks.GetLength(0)-1);
                float W(int k)=>k<0?0:w.masks[j,i,k];
                density=W(w.grass);
                if(density<.48f||W(w.paving)>.18f||W(w.soil)>.42f||W(w.ash)>.30f)break;
                var normal=d.GetInterpolatedNormal(u,v);
                if(normal.y<.79f)break;
                float y=t.SampleHeight(new Vector3(x,0,z))+p.y;
                if(y<=18.4f)break;
                root=new Vector3(x,y+.018f,z);
                // Check actual solid geometry: no blades inside an authored building, bridge or paved prop.
                if(Physics.Raycast(root+Vector3.up*36,Vector3.down,out RaycastHit hit,36.25f,~0,QueryTriggerInteraction.Ignore)
                    && hit.collider is not TerrainCollider && hit.collider.transform.IsChildOf(transform))break;
                return true;
            }
            root=default;density=0;return false;
        }
        IEnumerator Build(Vector2Int id)
        {
            // Always yield once so the coroutine handle is assigned even for an empty cell.
            yield return null;
            var windows=Windows(id);
            var rng=new System.Random(unchecked((int)WorldWearPolicy.CellSeed(id.x,id.y,819)));
            float Rand()=>(float)rng.NextDouble();
            vertices.Clear();indices.Clear();uv.Clear();colors.Clear();
            var origin=new Vector3(id.x*Cell,0,id.y*Cell);
            int lod=Lod(id);
            int count=Candidates(tier)/(lod==0?1:lod==1?2:4);
            var timer=System.Diagnostics.Stopwatch.StartNew();
            for(int i=0;i<count;i++)
            {
                // Distribute ground queries and mesh construction across frames, not just chunks.
                if((i&7)==0&&timer.Elapsed.TotalMilliseconds>=1.25)
                {yield return null;timer.Restart();}
                float x=origin.x+Rand()*Cell,z=origin.z+Rand()*Cell;
                if(!Ground(windows,x,z,out var root,out float density)||Rand()>density)continue;
                float moisture=WorldWearPolicy.Moisture(x,z);
                for(int b=0;b<(lod==0?3:lod==1?2:1);b++)
                {
                    float angle=Rand()*Mathf.PI*2;
                    Vector3 side=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                    float height=Mathf.Lerp(.14f,.48f,Rand())*Mathf.Lerp(.72f,1.15f,moisture);
                    float width=Mathf.Lerp(.017f,.042f,Rand());
                    var tint=Color.Lerp(new Color(.17f,.25f,.075f),new Color(.31f,.42f,.13f),Rand());
                    if(lod==2)AddDistantBlade(root-origin,side,height,width*1.5f,tint);
                    else AddBlade(root-origin+side*Rand()*.06f,side,height,width,tint);
                }
            }
            var chunk=new GameObject("Grass cell "+id.x+":"+id.y);
            chunk.transform.SetParent(transform);chunk.transform.position=origin;
            chunks.Add(id,chunk);
            chunkLods.Add(id,lod);building=null;
            // Empty cells are cached too, so water, roads and desert don't continually requeue.
            if(indices.Count==0)yield break;
            var mesh=new Mesh{name="Folded grass blades",indexFormat=IndexFormat.UInt16};
            mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetColors(colors);mesh.SetTriangles(indices,0);
            mesh.RecalculateNormals();mesh.RecalculateBounds();
            var box=mesh.bounds;box.Expand(.45f);mesh.bounds=box;
            chunk.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=chunk.AddComponent<MeshRenderer>();renderer.sharedMaterial=material;
            renderer.receiveShadows=true;renderer.shadowCastingMode=ShadowCastingMode.Off;
            TriangleCount+=indices.Count/3;
            mesh.UploadMeshData(true);
        }
        void AddDistantBlade(Vector3 p,Vector3 side,float h,float width,Color tint)
        {
            int k=vertices.Count;
            vertices.Add(p-side*width);vertices.Add(p+side*width);vertices.Add(p+Vector3.up*h);
            uv.Add(new Vector2(0,0));uv.Add(new Vector2(1,0));uv.Add(new Vector2(.5f,1));
            colors.Add(tint*.62f);colors.Add(tint*.62f);colors.Add(tint);
            indices.Add(k);indices.Add(k+2);indices.Add(k+1);
        }
        void AddBlade(Vector3 p,Vector3 side,float h,float width,Color tint)
        {
            int k=vertices.Count;
            Vector3 bend=new Vector3(-side.z,0,side.x)*h*.30f;
            vertices.Add(p-side*width*.5f);vertices.Add(p+side*width*.5f);
            Vector3 mid=p+Vector3.up*h*.55f+bend*.28f;
            vertices.Add(mid-side*width*.31f);vertices.Add(mid+side*width*.31f);
            vertices.Add(p+Vector3.up*h+bend);
            uv.Add(new Vector2(0,0));uv.Add(new Vector2(1,0));uv.Add(new Vector2(0,.55f));uv.Add(new Vector2(1,.55f));uv.Add(new Vector2(.5f,1));
            colors.Add(tint*.62f);colors.Add(tint*.62f);colors.Add(tint*.86f);colors.Add(tint*.86f);colors.Add(tint);
            indices.Add(k);indices.Add(k+2);indices.Add(k+1);indices.Add(k+1);indices.Add(k+2);indices.Add(k+3);indices.Add(k+2);indices.Add(k+4);indices.Add(k+3);
        }
        void Remove(Vector2Int id)
        {
            if(!chunks.TryGetValue(id,out var g))return;chunks.Remove(id);chunkLods.Remove(id);
            if(g==null)return;
            Mesh m=null;
            if(g.TryGetComponent<MeshFilter>(out var filter)&&filter!=null)m=filter.sharedMesh;
            if(m!=null){TriangleCount-=(int)(m.GetIndexCount(0)/3);Destroy(m);}
            Destroy(g);
        }
        void OnDestroy()
        {
            foreach(var id in new List<Vector2Int>(chunks.Keys))Remove(id);
            if(material!=null)Destroy(material);
        }
        void OnDisable()
        {
            if(building!=null)StopCoroutine(building);building=null;
            centre=new Vector2Int(int.MinValue,int.MinValue);
        }
    }
}
