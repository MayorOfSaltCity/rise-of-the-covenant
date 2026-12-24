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

}
