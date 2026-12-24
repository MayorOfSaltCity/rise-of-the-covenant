using System.Collections.Generic;
using UnityEngine;

namespace Covenant.Weathering
{
    /// <summary>Authored volcanic landmark profile, evaluated in world metres by both the assembler and preview.</summary>
    public static class VolcanoProfile
    {
        // The old menu's highest raw heightmap sample, not a relocated landmark.
        public static readonly Vector2 Centre = new Vector2(600,1624);
        public const float Radius=160, CraterFloor=126, Rim=160;

        static float Smooth(float a,float b,float v) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,v));
        static float Angle(float theta,float axis) => Mathf.DeltaAngle(theta*Mathf.Rad2Deg,axis*Mathf.Rad2Deg)*Mathf.Deg2Rad;
        public static float Distance(float x,float z) => Vector2.Distance(new Vector2(x,z),Centre);
        static float Flow(float r,float theta,float axis,float length,float phase)
        {
            // Older flows fork and widen downslope; the tongue stops with a rounded toe.
            float meander=axis+.17f*Mathf.Sin(r*.025f+phase)+.075f*Mathf.Sin(r*.071f+phase);
            float width=5+r*.065f;
            float offset=Mathf.Abs(Angle(theta,meander))*r;
            float cross=1-Smooth(width*.28f,width,offset);
            float start=Smooth(28,40,r);
            float toe=1-Smooth(length-14,length,r);
            return cross*start*toe;
        }
        public static float FlowMask(float x,float z)
        {
            Vector2 p=new Vector2(x,z)-Centre;
            float r=p.magnitude;if(r<28||r>=Radius)return 0;
            float theta=Mathf.Atan2(p.y,p.x);
            return Mathf.Max(Flow(r,theta,.25f,147,1.4f),
                Flow(r,theta,1.48f,120,3.1f),
                Flow(r,theta,2.9f,151,5.2f),
                Flow(r,theta,-1.85f,137,2.1f),
                Flow(r,theta,-.7f,112,4.3f));
        }
        public static float Height(float x,float z,float original)
        {
            Vector2 p=new Vector2(x,z)-Centre;
            float r=p.magnitude;
            if(r>=Radius)return original;
            float theta=Mathf.Atan2(p.y,p.x);
            float rimRadius=27+3*Mathf.Sin(theta*3+.4f)+1.8f*Mathf.Sin(theta*5);
            float ringHeight=Rim+2.6f*Mathf.Sin(theta*4+.6f)+1.3f*Mathf.Sin(theta*7);
            float target;
            if(r<=rimRadius)
            {
                target=Mathf.Lerp(CraterFloor,ringHeight,Smooth(8,rimRadius,r));
            }
            else
            {
                float slope=Mathf.InverseLerp(rimRadius,Radius,r);
                target=Mathf.Lerp(ringHeight,77,Mathf.Pow(slope,.86f));
                float flankMask=Smooth(rimRadius,rimRadius+9,r)*(1-Smooth(123,Radius,r));
                float erosion=(Mathf.Sin(theta*8+r*.016f)+.45f*Mathf.Sin(theta*13-r*.036f))*1.7f;
                // Raised solidified lobes bordered by eroded gullies: real relief, not decals.
                target+=flankMask*(erosion+5.5f*FlowMask(x,z));
            }
            float blend=1-Smooth(115,Radius,r);
            return Mathf.Lerp(original,target,blend);
        }
        public static float BareRockMask(float x,float z) => 1-Smooth(135,Radius,Distance(x,z));
        public static float AshFraction(float x,float z)
        {
            float r=Distance(x,z);
            return Mathf.Lerp(.16f,.88f,Smooth(35,135,r))*(1-.64f*FlowMask(x,z));
        }
        public static bool Contains(Terrain t,float x,float z)
        {
            if(t==null||t.terrainData==null)return false;
            var p=t.transform.position;var s=t.terrainData.size;
            return x>=p.x&&x<=p.x+s.x&&z>=p.z&&z<=p.z+s.z;
        }
        public static bool TrySample(Terrain[] terrains,float x,float z,out float height)
        {
            foreach(var t in terrains)if(Contains(t,x,z))
            {height=t.SampleHeight(new Vector3(x,0,z))+t.transform.position.y;return true;}
            height=0;return false;
        }
        public static bool TryVent(Terrain[] terrains,out Vector3 vent)
        {
            if(TrySample(terrains,Centre.x,Centre.y,out float y))
            {vent=new Vector3(Centre.x,y,Centre.y);return true;}
            vent=default;return false;
        }
    }

    /// <summary>Non-destructive preview on cloned affected terrain tiles. Full assembly bakes the same profile.</summary>
    public sealed class VolcanoTerrainShape : MonoBehaviour
    {
        sealed class Tile
        {
            public Terrain Terrain;public TerrainCollider Collider;
            public TerrainData Original,Clone;
        }
        readonly List<Tile> changed=new List<Tile>();
        bool prepared;
        public bool Prepare()
        {
            if(prepared)return true;
            var terrains=GetComponentsInChildren<Terrain>(true);
            if(!VolcanoProfile.TryVent(terrains,out var vent))return false;
            // Reassembled terrain already has this profile. Don't apply the blended edge twice.
            if(Mathf.Abs(vent.y-VolcanoProfile.CraterFloor)<.5f &&
                VolcanoProfile.TrySample(terrains,VolcanoProfile.Centre.x+27,VolcanoProfile.Centre.y,out float rim) &&
                rim>VolcanoProfile.CraterFloor+20)
            {prepared=true;return true;}
            foreach(var terrain in terrains)
            {
                var orig=terrain.terrainData;if(orig==null)continue;
                var p=terrain.transform.position;var s=orig.size;
                float nearX=Mathf.Clamp(VolcanoProfile.Centre.x,p.x,p.x+s.x);
                float nearZ=Mathf.Clamp(VolcanoProfile.Centre.y,p.z,p.z+s.z);
                if(VolcanoProfile.Distance(nearX,nearZ)>=VolcanoProfile.Radius)continue;
                var clone=Instantiate(orig);clone.name=orig.name+" (volcano preview)";
                var collider=terrain.GetComponent<TerrainCollider>();
                changed.Add(new Tile{Terrain=terrain,Collider=collider,Original=orig,Clone=clone});
                int n=clone.heightmapResolution;
                var heights=clone.GetHeights(0,0,n,n);
                for(int z=0;z<n;z++)for(int x=0;x<n;x++)
                {
                    float wx=p.x+x*s.x/(n-1),wz=p.z+z*s.z/(n-1);
                    float h=p.y+heights[z,x]*s.y;
                    heights[z,x]=Mathf.Clamp01((VolcanoProfile.Height(wx,wz,h)-p.y)/s.y);
                }
                clone.SetHeights(0,0,heights);
                Paint(clone,p);
                var trees=new List<TreeInstance>();
                foreach(var tree in clone.treeInstances)
                {
                    float x=p.x+tree.position.x*s.x,z=p.z+tree.position.z*s.z;
                    if(VolcanoProfile.Distance(x,z)>=VolcanoProfile.Radius)trees.Add(tree);
                }
                clone.SetTreeInstances(trees.ToArray(),true);
                terrain.terrainData=clone;
                if(collider!=null)collider.terrainData=clone;
                terrain.Flush();
            }
            prepared=true;return true;
        }
        static void Paint(TerrainData data,Vector3 origin)
        {
            int rock=-1,ash=-1;
            for(int i=0;i<data.terrainLayers.Length;i++)
            {
                var layer=data.terrainLayers[i];if(layer==null)continue;
                if(layer.name=="rock")rock=i;else if(layer.name=="ash")ash=i;
            }
            if(rock<0||ash<0)return;
            int w=data.alphamapWidth,h=data.alphamapHeight;
            var weights=data.GetAlphamaps(0,0,w,h);
            for(int z=0;z<h;z++)for(int x=0;x<w;x++)
            {
                float wx=origin.x+(x+.5f)*data.size.x/w,wz=origin.z+(z+.5f)*data.size.z/h;
                float mask=VolcanoProfile.BareRockMask(wx,wz);if(mask<=0)continue;
                for(int k=0;k<weights.GetLength(2);k++)weights[z,x,k]*=1-mask;
                float a=VolcanoProfile.AshFraction(wx,wz);
                weights[z,x,ash]+=mask*a;weights[z,x,rock]+=mask*(1-a);
            }
            data.SetAlphamaps(0,0,weights);
        }
        void OnDestroy()
        {
            foreach(var tile in changed)
            {
                if(tile.Terrain!=null&&tile.Terrain.terrainData==tile.Clone)tile.Terrain.terrainData=tile.Original;
                if(tile.Collider!=null&&tile.Collider.terrainData==tile.Clone)tile.Collider.terrainData=tile.Original;
                if(tile.Clone!=null)Destroy(tile.Clone);
            }
            changed.Clear();
        }
    }
}
