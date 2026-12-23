using System.Collections.Generic;
using Covenant.Climate;
using Covenant.Performance;
using UnityEngine;
using UnityEngine.Rendering;

namespace Covenant.Weathering
{
    // Built-in render pipeline: bounded local light pool and a directional key driven by the climate clock.
    // Does not modify authored lights/materials on disk or add lights to every building.
    [DefaultExecutionOrder(100)]
    public sealed class WorldLighting : MonoBehaviour
    {
        struct Emitter { public Vector3 position; public bool forge; public float phase; }
        readonly List<Emitter> emitters = new();
        readonly List<Light> pool = new();
        const int MaxLights=6;
        Light sun;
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
        float reviewHour=9f;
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
            sun=RenderSettings.sun;
            if(sun==null)foreach(var light in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if(light.type==LightType.Directional){sun=light;break;}
            if(sun==null)return;
            priorSunRotation=sun.transform.rotation;priorSunColor=sun.color;priorSunIntensity=sun.intensity;
            priorShadows=sun.shadows;priorSunStrength=sun.shadowStrength;
            priorSky=RenderSettings.ambientSkyColor;priorEquator=RenderSettings.ambientEquatorColor;priorGround=RenderSettings.ambientGroundColor;
            priorAmbient=RenderSettings.ambientIntensity;priorAmbientMode=RenderSettings.ambientMode;
            priorReflection=RenderSettings.reflectionIntensity;priorFog=RenderSettings.fogColor;
            priorFogEnabled=RenderSettings.fog;priorFogMode=RenderSettings.fogMode;priorDensity=RenderSettings.fogDensity;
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
            if(!hasWeather)reviewHour+=Time.deltaTime/60f;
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
            float hour=hasWeather?weather.Hour:Mathf.Repeat(reviewHour,24);
            float clouds=hasWeather?Mathf.Clamp01(weather.CloudCover):.12f;
            float sunAngle=Mathf.Sin((hour-6)*Mathf.PI/12);
            daylight=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.08f,.72f,sunAngle));
            float warm=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.05f,.65f,sunAngle));
            float elevation=Mathf.Clamp(sunAngle*58f, -12,58);
            sun.transform.rotation=Quaternion.Euler(elevation,Mathf.Repeat((hour-6)*15f+65f,360),0);
            sun.color=Color.Lerp(new Color(1f,.96f,.87f),new Color(1f,.65f,.32f),warm*.8f);
            sun.intensity=Mathf.Lerp(.04f,1.7f,daylight)*(1-clouds*.72f);
            sun.shadows=LightShadows.Soft;sun.shadowStrength=.92f;
            // Preserve directional cool-vs-warm contrast. Sky fill drops at night rather than washing out shadows.
            RenderSettings.ambientMode=AmbientMode.Trilight;
            RenderSettings.ambientSkyColor=Color.Lerp(new Color(.025f,.04f,.07f),new Color(.31f,.40f,.52f),daylight);
            RenderSettings.ambientEquatorColor=Color.Lerp(new Color(.018f,.023f,.035f),new Color(.16f,.19f,.23f),daylight);
            RenderSettings.ambientGroundColor=Color.Lerp(new Color(.012f,.014f,.019f),new Color(.105f,.083f,.06f),daylight);
            RenderSettings.ambientIntensity=1;
            RenderSettings.reflectionIntensity=Mathf.Lerp(.14f,1.05f,daylight);
            RenderSettings.fog=true;RenderSettings.fogMode=FogMode.Exponential;
            RenderSettings.fogDensity=Mathf.Lerp(.0008f,.003f,clouds);
            RenderSettings.fogColor=Color.Lerp(new Color(.055f,.075f,.12f),Color.Lerp(new Color(.52f,.63f,.73f),new Color(.52f,.55f,.57f),clouds),daylight);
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
            if(sun==null)return;
            sun.transform.rotation=priorSunRotation;sun.color=priorSunColor;sun.intensity=priorSunIntensity;
            sun.shadows=priorShadows;sun.shadowStrength=priorSunStrength;
            if(gameObject.scene.isLoaded && gameObject.scene==UnityEngine.SceneManagement.SceneManager.GetActiveScene())
            {
                RenderSettings.ambientMode=priorAmbientMode;RenderSettings.ambientSkyColor=priorSky;RenderSettings.ambientEquatorColor=priorEquator;
                RenderSettings.ambientGroundColor=priorGround;RenderSettings.ambientIntensity=priorAmbient;RenderSettings.reflectionIntensity=priorReflection;
                RenderSettings.fog=priorFogEnabled;RenderSettings.fogMode=priorFogMode;RenderSettings.fogDensity=priorDensity;RenderSettings.fogColor=priorFog;
            }
        }
    }
}
