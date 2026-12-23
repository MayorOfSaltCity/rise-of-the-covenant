using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Covenant.Weathering
{
    /// <summary>One repeatable world-space cloud field is viewed in the sky and projected as a solar cookie.</summary>
    internal sealed class WorldSkyRig : IDisposable
    {
        const int Resolution=128;
        const float CookieSize=1536f;
        readonly Texture2D field,cookie;
        readonly Color32[] fieldPixels=new Color32[Resolution*Resolution],cookiePixels=new Color32[Resolution*Resolution];
        readonly Material priorSky,sky;
        Camera camera;
        CameraClearFlags priorFlags;
        Skybox overrideSky;
        Material priorOverride;
        Vector2 offset;
        double previousSeconds=double.NaN;
        float nextCookie,nextEnvironment;
        float lastCover=-1;
        Vector3 lastDirection,lastOrigin;
        Vector2 lastOffset;
        bool initializedCookie;
        public Material SkyMaterial=>sky;
        public WorldSkyRig()
        {
            priorSky=RenderSettings.skybox;
            field=new Texture2D(Resolution,Resolution,TextureFormat.RGBA32,false,true) {
                name="Covenant procedural cloud optical field",wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Bilinear };
            cookie=new Texture2D(Resolution,Resolution,TextureFormat.RGBA32,false,true) {
                name="Covenant cloud transmission cookie",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear };
            for(int y=0;y<Resolution;y++)
                for(int x=0;x<Resolution;x++)
                {
                    float u=x/(float)Resolution,v=y/(float)Resolution;
                    float n=.62f*TileNoise(u,v,5,91)+.25f*TileNoise(u,v,11,51)+.13f*TileNoise(u,v,23,13);
                    byte b=(byte)Mathf.RoundToInt(n*255);
                    fieldPixels[y*Resolution+x]=new Color32(b,b,b,255);
                }
            field.SetPixels32(fieldPixels);field.Apply(false,false);
            var shader=Resources.Load<Shader>("Covenant/WorldSky");
            if(shader!=null && shader.isSupported)
            {
                sky=new Material(shader){name="Covenant climate sky (runtime)"};
                sky.SetTexture("_CloudField",field);
                RenderSettings.skybox=sky;
            }
            else Debug.LogError("Covenant procedural sky shader is missing or unsupported.");
        }
        static float Hash(int x,int y,int salt)=> (WorldWearPolicy.CellSeed(x,y,salt)&0xffffff)/16777215f;
        static float TileNoise(float u,float v,int count,int salt)
        {
            float x=u*count,y=v*count;int ix=Mathf.FloorToInt(x),iy=Mathf.FloorToInt(y);
            float fx=x-ix,fy=y-iy;fx=fx*fx*(3-2*fx);fy=fy*fy*(3-2*fy);
            int a=ix%count,b=iy%count,c=(a+1)%count,d=(b+1)%count;
            return Mathf.Lerp(Mathf.Lerp(Hash(a,b,salt),Hash(c,b,salt),fx),Mathf.Lerp(Hash(a,d,salt),Hash(c,d,salt),fx),fy);
        }
        float Noise(Vector2 world)
        {
            float x=Mathf.Repeat((world.x+offset.x)/WorldLightingModel.CloudTile,1)*Resolution-.5f;
            float y=Mathf.Repeat((world.y+offset.y)/WorldLightingModel.CloudTile,1)*Resolution-.5f;
            int ix=Mathf.FloorToInt(x),iy=Mathf.FloorToInt(y);
            float Sample(int a,int b)=>fieldPixels[((b+Resolution)%Resolution)*Resolution+(a+Resolution)%Resolution].r/255f;
            return Mathf.Lerp(Mathf.Lerp(Sample(ix,iy),Sample(ix+1,iy),x-ix),Mathf.Lerp(Sample(ix,iy+1),Sample(ix+1,iy+1),x-ix),y-iy);
        }
        void RestoreCamera()
        {
            if(camera!=null)
            {
                camera.clearFlags=priorFlags;
                if(overrideSky!=null)overrideSky.material=priorOverride;
            }
            camera=null;overrideSky=null;priorOverride=null;
        }
        void Bind(Camera next)
        {
            if(sky==null||camera==next)return;
            RestoreCamera();camera=next;
            if(camera==null)return;
            priorFlags=camera.clearFlags;camera.clearFlags=CameraClearFlags.Skybox;
            overrideSky=camera.GetComponent<Skybox>();
            if(overrideSky!=null){priorOverride=overrideSky.material;overrideSky.material=sky;}
        }
        public void Apply(WorldLightingModel.Frame f,Light key,Camera next,double seconds,float windSpeed,float windDirection)
        {
            Bind(next);
            double elapsed=seconds-previousSeconds;
            float angle=windDirection*Mathf.Deg2Rad;
            Vector2 wind=new Vector2(Mathf.Sin(angle),Mathf.Cos(angle))*Mathf.Clamp(windSpeed,0,30);
            if(double.IsNaN(previousSeconds)||elapsed<0||elapsed>3600)
            {
                float seed=(float)(seconds%WorldLightingModel.CloudTile);
                offset=new Vector2(seed*.17f,seed*.11f);
            }
            else offset+=wind*(float)elapsed*.065f;
            offset=new Vector2(Mathf.Repeat(offset.x,WorldLightingModel.CloudTile),Mathf.Repeat(offset.y,WorldLightingModel.CloudTile));
            previousSeconds=seconds;
            if(sky!=null)
            {
                sky.SetColor("_Zenith",f.Zenith);sky.SetColor("_Horizon",f.Horizon);sky.SetColor("_CloudTint",f.CloudTint);
                sky.SetVector("_SunDirection",f.Sun);sky.SetVector("_MoonDirection",f.Moon);
                sky.SetFloat("_Daylight",f.Daylight);sky.SetFloat("_MoonPhase",f.MoonPhase);
                sky.SetVector("_CloudParams",new Vector4(f.Clouds,WorldLightingModel.CloudHeight,WorldLightingModel.CloudTile,0));
                sky.SetVector("_CloudOffset",new Vector4(offset.x,offset.y,0,0));
            }
            bool supportsGraphics=SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null;
            if(key!=null)
            {
                if(!supportsGraphics||f.Key.y<=.06f||f.Clouds<=.001f||sky==null)
                {
                    key.cookie=null;
                    key.intensity=f.KeyEnergy*f.Transmission;
                }
                else
                {
                    Vector3 centre=camera==null?Vector3.zero:camera.transform.position;
                    Vector3 origin=new Vector3(Mathf.Round(centre.x/64)*64,Mathf.Round(centre.y/64)*64,Mathf.Round(centre.z/64)*64);
                    if(!initializedCookie||Time.unscaledTime>=nextCookie && (Mathf.Abs(f.Clouds-lastCover)>.008f ||
                       (f.Key-lastDirection).sqrMagnitude>.00015f||(origin-lastOrigin).sqrMagnitude>1 ||
                       (offset-lastOffset).sqrMagnitude>16))
                    {
                        // Ray from each light-space texel to the horizontal cloud plane.
                        key.transform.position=origin;
                        Vector3 right=key.transform.right,up=key.transform.up;
                        for(int y=0;y<Resolution;y++)for(int x=0;x<Resolution;x++)
                        {
                            Vector3 p=origin+right*((x+.5f)/Resolution-.5f)*CookieSize+up*((y+.5f)/Resolution-.5f)*CookieSize;
                            float travel=(WorldLightingModel.CloudHeight-p.y)/Mathf.Max(.06f,f.Key.y);
                            Vector3 q=p+f.Key*travel;
                            byte t=(byte)Mathf.RoundToInt(255*WorldLightingModel.CloudTransmission(Noise(new Vector2(q.x,q.z)),f.Clouds));
                            cookiePixels[y*Resolution+x]=new Color32(t,t,t,t);
                        }
                        cookie.SetPixels32(cookiePixels);cookie.Apply(false,false);
                        lastCover=f.Clouds;lastDirection=f.Key;lastOrigin=origin;lastOffset=offset;
                        initializedCookie=true;nextCookie=Time.unscaledTime+.35f;
                    }
                    key.cookieSize=CookieSize;key.cookie=cookie;
                    // Retain a small global attenuation on renderers/tiers where cookies cannot be evaluated.
                    key.intensity=f.KeyEnergy*Mathf.Lerp(1,.86f,f.Clouds);
                }
            }
            // Refresh sky reflections sparingly. Ambient diffuse is supplied separately as a dynamic gradient.
            if(supportsGraphics&&sky!=null&&SystemInfo.supportsAsyncGPUReadback&&Time.unscaledTime>=nextEnvironment)
            {
                DynamicGI.UpdateEnvironment();nextEnvironment=Time.unscaledTime+12;
            }
            Shader.SetGlobalVector("_CovenantWind",new Vector4(wind.x,wind.y,(float)(seconds%4096),0));
        }
        public void Dispose()
        {
            RestoreCamera();
            if(RenderSettings.skybox==sky)RenderSettings.skybox=priorSky;
            if(sky!=null)UnityEngine.Object.Destroy(sky);
            UnityEngine.Object.Destroy(field);UnityEngine.Object.Destroy(cookie);
        }
    }
}
