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
        bool ownsSun, ownsWindowGlass;
        Texture priorCookie;
        float priorCookieSize;
        LightRenderMode priorRenderMode;
        Vector3 priorSunPosition;
        Material candleGlass, windowGlass;
        SolarDiffusion regionalAtmosphere;
        float candleTime;
        readonly Dictionary<MeshRenderer, Material[]> originalMaterials = new();
        readonly Dictionary<MeshFilter, Mesh> originalMeshes = new();
        readonly Dictionary<(Mesh,int), LampGeometry> lampGeometry = new();

        sealed class LampPart
        {
            public Bounds Bounds;
            public readonly List<int> Triangles = new();
        }
        sealed class LampGeometry
        {
            public bool HasWindows;
            public readonly List<Bounds> Lanterns = new();
            public readonly List<int> LanternTriangles = new(), WindowTriangles = new();
            public Mesh MixedMesh;
        }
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
            var renderers=GetComponentsInChildren<MeshRenderer>();
            // The saved glass material is already transparent. Reuse it for legacy panes;
            // generate an equivalent fallback only if no glass reference exists in the scene.
            foreach(var renderer in renderers)
            {
                foreach(var material in renderer.sharedMaterials)
                    if(material!=null&&material.name=="glass"){windowGlass=material;break;}
                if(windowGlass!=null)break;
            }
            if(windowGlass==null)
            {
                var standard=Shader.Find("Standard");
                if(standard!=null)
                {
                    windowGlass=new Material(standard){name="Runtime window glass"};
                    WorldWearPolicy.ConfigureWindowGlass(windowGlass);
                    ownsWindowGlass=true;
                }
            }
            foreach(var renderer in renderers) BindEmitters(renderer);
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

        void BindEmitters(MeshRenderer renderer)
        {
            var filter=renderer.GetComponent<MeshFilter>();
            var mesh=filter!=null?filter.sharedMesh:null;
            if(mesh==null)return;
            var materials=renderer.sharedMaterials;
            var replacement=new List<Material>(materials);
            Mesh renderMesh=mesh;
            bool changed=false;
            for(int i=0;i<materials.Length&&i<mesh.subMeshCount;i++)
            {
                if(materials[i]==null)continue;
                if(materials[i].name=="fire")
                {
                    var sub=mesh.GetSubMesh(i).bounds;
                    AddEmitter(renderer,sub,true);
                    continue;
                }
                if(materials[i].name!="lamp")continue;

                // Older window panes were authored using the same material as real lanterns.
                // Only compact lantern bodies may produce light: large/thin panes become glass.
                var geometry=ReadLampGeometry(renderMesh,i);
                if(geometry.HasWindows)
                {
                    if(windowGlass==null)continue; // Never create fake window lights even without a fallback shader.
                    if(geometry.Lanterns.Count==0||replacement.Count!=renderMesh.subMeshCount)
                    {
                        replacement[i]=windowGlass;
                        changed=true;
                        continue;
                    }
                    if(geometry.MixedMesh==null)
                    {
                        // Move only material indices; keep all vertices, normals, UVs and collisions unchanged.
                        var split=Instantiate(renderMesh);
                        split.name=renderMesh.name+" (window material split)";
                        int slot=split.subMeshCount;
                        split.subMeshCount=slot+1;
                        split.SetTriangles(geometry.LanternTriangles,i,false);
                        split.SetTriangles(geometry.WindowTriangles,slot,false);
                        geometry.MixedMesh=split;
                    }
                    renderMesh=geometry.MixedMesh;
                    replacement.Add(windowGlass);
                    changed=true;
                }
                if(geometry.Lanterns.Count==0)continue;
                if(candleGlass!=null){replacement[i]=candleGlass;changed=true;}
                foreach(var lantern in geometry.Lanterns)AddEmitter(renderer,lantern,false);
            }
            if(renderMesh!=mesh)
            {
                originalMeshes[filter]=mesh;
                filter.sharedMesh=renderMesh;
            }
            if(changed){originalMaterials[renderer]=materials;renderer.sharedMaterials=replacement.ToArray();}
        }

        void AddEmitter(MeshRenderer renderer,Bounds sub,bool forge)
        {
            Vector3 at=(sub.size.sqrMagnitude>.0001f?renderer.transform.TransformPoint(sub.center):renderer.bounds.center)+Vector3.up*.35f;
            emitters.Add(new Emitter{position=at,forge=forge,phase=at.x*.3f+at.z*.7f});
        }

        LampGeometry ReadLampGeometry(Mesh mesh,int slot)
        {
            var key=(mesh,slot);
            if(lampGeometry.TryGetValue(key,out var cached))return cached;
            var result=new LampGeometry();
            lampGeometry.Add(key,result);
            if(!mesh.isReadable){result.HasWindows=true;return result;}

            // Generated boxes are flat shaded and duplicate corner vertices, so join touching
            // triangle bounds rather than relying on shared vertex indices.
            var vertices=mesh.vertices;
            var indices=mesh.GetTriangles(slot);
            var parts=new List<LampPart>();
            for(int i=0;i+2<indices.Length;i+=3)
            {
                var part=new LampPart{Bounds=new Bounds(vertices[indices[i]],Vector3.zero)};
                part.Bounds.Encapsulate(vertices[indices[i+1]]);
                part.Bounds.Encapsulate(vertices[indices[i+2]]);
                part.Triangles.Add(indices[i]);part.Triangles.Add(indices[i+1]);part.Triangles.Add(indices[i+2]);
                for(int k=0;k<parts.Count;)
                {
                    var padded=parts[k].Bounds;
                    padded.Expand(.004f);
                    if(!part.Bounds.Intersects(padded)){k++;continue;}
                    part.Bounds.Encapsulate(parts[k].Bounds);
                    part.Triangles.AddRange(parts[k].Triangles);
                    parts.RemoveAt(k);k=0;
                }
                parts.Add(part);
            }
            foreach(var part in parts)
            {
                var size=part.Bounds.size;
                // Authored lantern boxes are .28 x .40 x .28 m; all legacy window boxes
                // are taller than this, even when their horizontal axes are rotated.
                bool lantern=size.y>=.23f&&size.y<=.55f&&Mathf.Min(size.x,size.z)>=.15f&&Mathf.Max(size.x,size.z)<=.55f;
                if(lantern){result.Lanterns.Add(part.Bounds);result.LanternTriangles.AddRange(part.Triangles);}
                else{result.HasWindows=true;result.WindowTriangles.AddRange(part.Triangles);}
            }
            return result;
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
            if(camera!=null && (regionalAtmosphere==null||regionalAtmosphere.gameObject!=camera.gameObject))
            {
                if(regionalAtmosphere!=null)Destroy(regionalAtmosphere);
                regionalAtmosphere=camera.GetComponent<SolarDiffusion>();
                if(regionalAtmosphere==null)regionalAtmosphere=camera.gameObject.AddComponent<SolarDiffusion>();
                else regionalAtmosphere.enabled=true;
            }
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
            // No distance-based colour wash. Actual local particles and sky lighting remain.
            RenderSettings.fog=false;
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
            if(regionalAtmosphere!=null)Destroy(regionalAtmosphere);
            foreach(var pair in originalMaterials)if(pair.Key!=null)pair.Key.sharedMaterials=pair.Value;
            foreach(var pair in originalMeshes)if(pair.Key!=null)pair.Key.sharedMesh=pair.Value;
            foreach(var geometry in lampGeometry.Values)if(geometry.MixedMesh!=null)Destroy(geometry.MixedMesh);
            if(ownsWindowGlass&&windowGlass!=null)Destroy(windowGlass);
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
