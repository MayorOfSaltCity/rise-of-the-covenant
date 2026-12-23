using System.Collections.Generic;
using Covenant.Climate;
using Covenant.Integration;
using Covenant.Performance;
using UnityEngine;
using UnityEngine.Rendering;

namespace Covenant.Weathering
{
    // Built-in render pipeline: one celestial key, one reflected directional fill, and baked surface transfer.
    // Does not modify authored lights/materials on disk or add lights to every building.
    [DefaultExecutionOrder(100)]
    public sealed class WorldLighting : MonoBehaviour
    {
        struct Emitter { public Vector3 position; public bool forge; public float phase; }
        readonly List<Emitter> emitters = new();
        readonly List<Light> pool = new();
        const int MaxLights=6;
        Light sun, reflected, priorSunReference;
        WorldSkyRig skyRig;
        QuestWorldClock clock;
        bool ownsSun;
        Texture priorCookie;
        float priorCookieSize;
        LightRenderMode priorRenderMode;
        Vector3 priorSunPosition;
        Material candleGlass;
        SolarDiffusion diffusion;
        float candleTime;
        readonly Dictionary<MeshRenderer, Material[]> originalMaterials = new();
        ClimateDirector climate;
        MobilePerformance performance;
        WeatherState weather;
        bool hasWeather;
        float next;
        float daylight;
        const double ReviewSeconds=9*3600d;
        bool initialized;
        Color priorSky,priorEquator,priorGround,priorFog;
        float priorAmbient,priorReflection,priorDensity,priorSunIntensity,priorSunStrength;
        bool priorFogEnabled;
        FogMode priorFogMode;
        AmbientMode priorAmbientMode;
        LightShadows priorShadows;
        Quaternion priorSunRotation;
        Color priorSunColor;

        void Start()
        {
            priorSunReference=RenderSettings.sun;
            sun=priorSunReference;
            if(sun==null)foreach(var light in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if(light.type==LightType.Directional && light.gameObject.scene==gameObject.scene){sun=light;break;}
            if(sun==null){var key=new GameObject("Covenant celestial key");key.transform.SetParent(transform,false);sun=key.AddComponent<Light>();sun.type=LightType.Directional;ownsSun=true;}
            priorSunPosition=sun.transform.position;
            priorCookie=sun.cookie;priorCookieSize=sun.cookieSize;priorRenderMode=sun.renderMode;
            RenderSettings.sun=sun;sun.renderMode=LightRenderMode.ForcePixel;
            var fill=new GameObject("Covenant reflected directional fill");
            fill.transform.SetParent(transform,false);
            reflected=fill.AddComponent<Light>();reflected.type=LightType.Directional;
            reflected.shadows=LightShadows.None;reflected.renderMode=LightRenderMode.ForcePixel;
            skyRig=new WorldSkyRig();
            initialized=true;
            priorSunRotation=sun.transform.rotation;priorSunColor=sun.color;priorSunIntensity=sun.intensity;
            priorShadows=sun.shadows;priorSunStrength=sun.shadowStrength;
            priorSky=RenderSettings.ambientSkyColor;priorEquator=RenderSettings.ambientEquatorColor;priorGround=RenderSettings.ambientGroundColor;
            priorAmbient=RenderSettings.ambientIntensity;priorAmbientMode=RenderSettings.ambientMode;
            priorReflection=RenderSettings.reflectionIntensity;priorFog=RenderSettings.fogColor;
            priorFogEnabled=RenderSettings.fog;priorFogMode=RenderSettings.fogMode;priorDensity=RenderSettings.fogDensity;
            clock=FindFirstObjectByType<QuestWorldClock>();
            climate=FindFirstObjectByType<ClimateDirector>();
            performance=FindFirstObjectByType<MobilePerformance>();
            if(climate!=null)climate.Updated+=Receive;
            var candleShader=Resources.Load<Shader>("Covenant/CandleGlass");
            if(candleShader!=null && candleShader.isSupported) candleGlass=new Material(candleShader){name="Covenant Candle Glass"};
            foreach(var renderer in GetComponentsInChildren<MeshRenderer>())
            {
                var mesh=renderer.GetComponent<MeshFilter>()?.sharedMesh;
                if(mesh==null)continue;
                var materials=renderer.sharedMaterials;
                var replacement=(Material[])materials.Clone();
                bool changed=false;
                for(int i=0;i<materials.Length && i<mesh.subMeshCount;i++)
                {
                    if(materials[i]==null)continue;
                    bool forge=materials[i].name=="fire";
                    if(!forge && materials[i].name!="lamp")continue;
                    if(!forge && candleGlass!=null){replacement[i]=candleGlass;changed=true;}
                    // Position the light at the actual emissive submesh, not the building's origin.
                    var sub=mesh.GetSubMesh(i).bounds;
                    Vector3 at=(sub.size.sqrMagnitude>.0001f?renderer.transform.TransformPoint(sub.center):renderer.bounds.center)+Vector3.up*.35f;
                    emitters.Add(new Emitter{position=at,forge=forge,phase=at.x*.3f+at.z*.7f});
                }
                if(changed){originalMaterials.Add(renderer,materials);renderer.sharedMaterials=replacement;}
            }
            for(int i=0;i<MaxLights;i++)
            {
                var obj=new GameObject("Pooled settlement light "+i);
                obj.transform.SetParent(transform,false);
                var light=obj.AddComponent<Light>();
                light.type=LightType.Point;light.renderMode=LightRenderMode.Auto;light.shadows=LightShadows.None;
                light.enabled=false;pool.Add(light);
            }
            ApplyAtmosphere();
        }

        void Receive(WeatherState state){weather=state;hasWeather=true;}
        void LateUpdate()
        {
            if(sun==null)return;
            if(clock==null)clock=FindFirstObjectByType<QuestWorldClock>();
            if(climate==null)
            {
                climate=FindFirstObjectByType<ClimateDirector>();
                if(climate!=null)climate.Updated+=Receive;
            }
            ApplyAtmosphere();
            candleTime+=Time.deltaTime;
            if(candleGlass!=null)candleGlass.SetFloat("_CandleTime",candleTime);
            var camera=Camera.main;
            if(camera!=null && (diffusion==null || diffusion.gameObject!=camera.gameObject))
            {
                if(diffusion!=null)Destroy(diffusion);
                diffusion=camera.GetComponent<SolarDiffusion>();
                if(diffusion==null)diffusion=camera.gameObject.AddComponent<SolarDiffusion>();
            }
            if(diffusion!=null){diffusion.Sun=sun;diffusion.Daylight=daylight;diffusion.Density=RenderSettings.fogDensity;}
            foreach(var light in pool)if(light.enabled)
            {
                float t=candleTime+light.transform.position.x*.3f+light.transform.position.z*.7f;
                light.intensity=(light.range>6?2.4f:1.7f*(1-daylight*.6f))*(.83f+.10f*Mathf.Sin(t*7.3f)+.05f*Mathf.Sin(t*13.7f)+.02f*Mathf.Sin(t*23.1f));
            }
            if(Time.unscaledTime<next)return;
            next=Time.unscaledTime+.35f;
            RefreshLights();
        }

        void ApplyAtmosphere()
        {
            double seconds=clock!=null?clock.WorldSeconds:ReviewSeconds;
            float clouds=hasWeather?Mathf.Clamp01(weather.CloudCover):.35f;
            var frame=WorldLightingModel.Evaluate(seconds,clouds);
            daylight=frame.Daylight;
            // The sun and moon share the same shadow-casting key slot; never emit a below-horizon sun.
            sun.transform.rotation=Quaternion.LookRotation(-frame.Key,Vector3.up);
            sun.color=frame.KeyColor;
            sun.intensity=frame.KeyEnergy*frame.Transmission;
            sun.shadows=LightShadows.Soft;sun.shadowStrength=Mathf.Lerp(.76f,.92f,daylight);
            reflected.transform.rotation=Quaternion.LookRotation(-frame.Reflected,Vector3.up);
            reflected.color=frame.ReflectedColor;reflected.intensity=frame.ReflectedEnergy;
            skyRig.Apply(frame,sun,Camera.main,seconds,hasWeather?weather.WindSpeed:3.5f,hasWeather?weather.WindDirection:45f);
            // Low-frequency light from the actual atmosphere, preserving differentiation after sunset.
            RenderSettings.ambientMode=AmbientMode.Trilight;
            RenderSettings.ambientSkyColor=frame.Sky;RenderSettings.ambientEquatorColor=frame.Equator;RenderSettings.ambientGroundColor=frame.Ground;
            RenderSettings.ambientIntensity=1;
            RenderSettings.reflectionIntensity=Mathf.Lerp(.23f,.9f,daylight);
            RenderSettings.fog=true;RenderSettings.fogMode=FogMode.Exponential;
            RenderSettings.fogDensity=Mathf.Lerp(.00075f,.0028f,clouds);
            RenderSettings.fogColor=Color.Lerp(frame.Horizon,frame.CloudTint,clouds*.40f);
            // The third contribution is local radial transport, not a third sun.
            Shader.SetGlobalVector("_CovenantBounceWeights",WorldLightingModel.BounceWeights(frame.Key));
            Color radiance=frame.KeyColor*(frame.KeyEnergy*frame.Transmission);
            Shader.SetGlobalVector("_CovenantBounceRadiance",new Vector4(radiance.r,radiance.g,radiance.b,0));
        }

        void RefreshLights()
        {
            var cam=Camera.main;
            if(cam==null)return;
            var position=cam.transform.position;
            emitters.Sort((a,b)=>(a.position-position).sqrMagnitude.CompareTo((b.position-position).sqrMagnitude));
            var name=QualitySettings.names[QualitySettings.GetQualityLevel()];
            int cap=name=="Very Low"||name=="Low"?0:name=="Medium"?2:MaxLights;
            if(performance!=null)cap=Mathf.Min(cap,performance.Tier==PerformanceTier.Low?0:performance.Tier==PerformanceTier.Balanced?2:MaxLights);
            int selected=0;
            foreach(var emitter in emitters)
            {
                if(selected>=cap || (emitter.position-position).sqrMagnitude>40*40)break;
                if(!emitter.forge && daylight>.8f)continue;
                var light=pool[selected++];
                light.enabled=true;light.transform.position=emitter.position;
                light.color=emitter.forge?new Color(1,.41f,.12f):new Color(1,.69f,.32f);
                light.range=emitter.forge?7f:5f;
                light.intensity=(emitter.forge?2.4f:1.7f)*(.9f+.1f*Mathf.Sin(Time.time*4.3f+emitter.phase))*(emitter.forge?1:1-daylight*.6f);
            }
            for(int i=selected;i<pool.Count;i++)pool[i].enabled=false;
        }

        void OnDestroy()
        {
            if(diffusion!=null)Destroy(diffusion);
            foreach(var pair in originalMaterials)if(pair.Key!=null)pair.Key.sharedMaterials=pair.Value;
            if(candleGlass!=null)Destroy(candleGlass);
            if(climate!=null)climate.Updated-=Receive;
            if(!initialized)return;
            if(reflected!=null)Destroy(reflected.gameObject);
            if(sun!=null)
            {
                sun.cookie=priorCookie;sun.cookieSize=priorCookieSize;sun.renderMode=priorRenderMode;
                sun.transform.position=priorSunPosition;
                if(ownsSun)Destroy(sun.gameObject);
            }
            skyRig?.Dispose();
            if(sun!=null&&!ownsSun)
            {
                sun.transform.rotation=priorSunRotation;sun.color=priorSunColor;sun.intensity=priorSunIntensity;
                sun.shadows=priorShadows;sun.shadowStrength=priorSunStrength;
            }
            Shader.SetGlobalVector("_CovenantBounceRadiance",Vector4.zero);
            if(gameObject.scene.isLoaded && gameObject.scene==UnityEngine.SceneManagement.SceneManager.GetActiveScene())
            {
                RenderSettings.sun=priorSunReference;
                RenderSettings.ambientMode=priorAmbientMode;RenderSettings.ambientSkyColor=priorSky;RenderSettings.ambientEquatorColor=priorEquator;
                RenderSettings.ambientGroundColor=priorGround;RenderSettings.ambientIntensity=priorAmbient;RenderSettings.reflectionIntensity=priorReflection;
                RenderSettings.fog=priorFogEnabled;RenderSettings.fogMode=priorFogMode;RenderSettings.fogDensity=priorDensity;RenderSettings.fogColor=priorFog;
            }
        }
    }
}
