using System;
using System.Collections.Generic;
using UnityEngine;

namespace Covenant.Weathering
{
    public static class AtmosphereTransport
    {
        // dL = T * (1 - exp(-extinction * distance)) * sourceRadiance.
        // Source radiance already includes the material's scattering fraction and actual incident light.
        public static float Transmittance(float extinction,float distance)
            => Mathf.Exp(-Mathf.Max(0,extinction)*Mathf.Max(0,distance));
        public static Vector3 Integrate(Vector3 incoming,Vector3 sourceRadiance,float extinction,float distance)
        {
            float t=Transmittance(extinction,distance);
            return incoming*t+sourceRadiance*(1-t);
        }
        public static float Kernel(float distance,float radius,float opacity)
        {
            float q=Mathf.Clamp01(1-distance*distance/Mathf.Max(.001f,radius*radius));
            return q*q*Mathf.Clamp01(opacity);
        }
    }

    /// <summary>Bounded world-aligned participating-media grid; no semantic colour rules.</summary>
    public sealed class RegionalAtmosphereField : IDisposable
    {
        const int NX=32,NY=16,NZ=32;
        const float Cell=32,AirExtinction=.00016f;
        const int Count=NX*NY*NZ, MaxLocalLights=12;
        public static readonly Vector3 Size=new Vector3(NX*Cell,NY*Cell,NZ*Cell);
        readonly float[] extinction=new float[Count];
        readonly Vector3[] scatter=new Vector3[Count];
        readonly Color[] voxels=new Color[Count];
        readonly List<Light> localLights=new List<Light>();
        public Texture3D Texture{get;private set;}
        public Vector3 Origin{get;private set;}
        public RegionalAtmosphereField()
        {
            Texture=new Texture3D(NX,NY,NZ,TextureFormat.RGBAHalf,false)
            {name="Regional optical density and incident radiance",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear};
        }
        static Vector3 RGB(Color c)=>new Vector3(c.r,c.g,c.b);
        static int I(int x,int y,int z)=>x+NX*(y+NY*z);
        Vector3 Centre(int x,int y,int z)=>Origin+new Vector3(x+.5f,y+.5f,z+.5f)*Cell;
        static float Snap(float v)=>Mathf.Floor(v/Cell)*Cell;
        public void Rebuild(Vector3 observer)
        {
            Origin=new Vector3(Snap(observer.x),Snap(observer.y),Snap(observer.z))-Size*.5f;
            // The clear carrier medium has an optical density, not an imposed RGB tint.
            for(int z=0;z<NZ;z++)for(int y=0;y<NY;y++)for(int x=0;x<NX;x++)
            {
                int i=I(x,y,z);
                float air=AirExtinction*Mathf.Exp(-Mathf.Max(0,Centre(x,y,z).y)/8000f);
                extinction[i]=air;
                scatter[i]=Vector3.one*(air*.72f);
            }
            foreach(var source in AtmosphericMediumSource.Active)
                if(source!=null&&source.isActiveAndEnabled)source.Deposit(this);

            // Scene lights, not an emitter name or a hand-coded hue, determine regional radiance.
            Vector3 ambient=RGB(RenderSettings.ambientSkyColor)*.68f+RGB(RenderSettings.ambientEquatorColor)*.32f;
            localLights.Clear();
            foreach(var light in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if(light==null||!light.isActiveAndEnabled||light.intensity<=0)continue;
                if(light.type==LightType.Directional)ambient+=RGB(light.color)*light.intensity*.20f;
                else if(light.type==LightType.Point||light.type==LightType.Spot)
                {
                    Vector3 near=Vector3.Max(Origin,Vector3.Min(Origin+Size,light.transform.position));
                    if((near-light.transform.position).sqrMagnitude<light.range*light.range)localLights.Add(light);
                }
            }
            localLights.Sort((a,b)=>
                (b.intensity*b.range*b.range).CompareTo(a.intensity*a.range*a.range));
            int lights=Mathf.Min(MaxLocalLights,localLights.Count);
            for(int z=0;z<NZ;z++)for(int y=0;y<NY;y++)for(int x=0;x<NX;x++)
            {
                int i=I(x,y,z);Vector3 p=Centre(x,y,z);Vector3 incident=ambient;
                for(int j=0;j<lights;j++)
                {
                    var light=localLights[j];Vector3 delta=p-light.transform.position;
                    float d2=delta.sqrMagnitude,range2=light.range*light.range;
                    if(d2>=range2||range2<.001f)continue;
                    // Smooth inverse-distance falloff with the actual Unity light's range.
                    float edge=1-d2/range2;
                    float attenuation=edge*edge/(1+10*d2/range2);
                    if(light.type==LightType.Spot)
                    {
                        float cone=Vector3.Dot(light.transform.forward,delta.normalized);
                        float outer=Mathf.Cos(light.spotAngle*.5f*Mathf.Deg2Rad);
                        float inner=Mathf.Cos(light.innerSpotAngle*.5f*Mathf.Deg2Rad);
                        attenuation*=Mathf.SmoothStep(0,1,Mathf.InverseLerp(outer,Mathf.Max(outer+.001f,inner),cone));
                    }
                    incident+=RGB(light.color)*(light.intensity*attenuation);
                }
                float ext=extinction[i];
                Vector3 source=Vector3.Scale(scatter[i]/Mathf.Max(ext,1e-6f),incident);
                voxels[i]=new Color(Mathf.Clamp(source.x,0,8),Mathf.Clamp(source.y,0,8),Mathf.Clamp(source.z,0,8),Mathf.Min(ext,.12f));
            }
            Texture.SetPixels(voxels);Texture.Apply(false,false);
        }
        public void Deposit(Vector3 position,float radius,float opacity,float coefficient,Color albedo)
        {
            if(radius<=0||opacity<=0||coefficient<=0)return;
            float effective=Mathf.Max(radius,Cell*.8f);
            float fraction=Mathf.Min(1,Mathf.Pow(radius/Mathf.Max(effective,.001f),3));
            Vector3 lo=(position-Vector3.one*effective-Origin)/Cell,hi=(position+Vector3.one*effective-Origin)/Cell;
            int x0=Mathf.Max(0,Mathf.FloorToInt(lo.x)),x1=Mathf.Min(NX-1,Mathf.CeilToInt(hi.x));
            int y0=Mathf.Max(0,Mathf.FloorToInt(lo.y)),y1=Mathf.Min(NY-1,Mathf.CeilToInt(hi.y));
            int z0=Mathf.Max(0,Mathf.FloorToInt(lo.z)),z1=Mathf.Min(NZ-1,Mathf.CeilToInt(hi.z));
            Vector3 colour=RGB(albedo);
            for(int z=z0;z<=z1;z++)for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++)
            {
                float sigma=AtmosphereTransport.Kernel(Vector3.Distance(position,Centre(x,y,z)),effective,opacity)*coefficient*fraction;
                int i=I(x,y,z);extinction[i]+=sigma;scatter[i]+=colour*sigma;
            }
        }
        public void Dispose(){if(Texture!=null)UnityEngine.Object.Destroy(Texture);Texture=null;}
    }
}
