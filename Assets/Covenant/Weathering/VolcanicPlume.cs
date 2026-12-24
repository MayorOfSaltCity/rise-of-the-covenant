using System.Collections.Generic;
using Covenant.Climate;
using UnityEngine;
using UnityEngine.Rendering;

namespace Covenant.Weathering
{
    /// <summary>Presentation-only volcano. Mesh lava, alpha flame cards and alpha smoke spheres.
    /// Uses the existing menu vista's summit search; never advances persistent world time.</summary>
    public sealed class VolcanicPlume : MonoBehaviour
    {
        GameObject plume;
        Mesh sphere;
        Texture2D noise;
        Material lavaMaterial, flameMaterial, smokeMaterial;
        ParticleSystem lava, flames, smoke;
        ClimateDirector climate;
        readonly Light[] craterLights = new Light[3];
        readonly Vector4[] lightPositions = new Vector4[3];
        readonly Vector4[] lightRadiance = new Vector4[3];
        public int CraterLightCount => craterLights.Length;
        float nextSearch, visualTime;
        bool attemptedShader;
        public bool MenuPresentation { get; set; }
        public bool Ready => plume != null;
        public ParticleSystem Lava => lava;
        public ParticleSystem Flames => flames;
        public ParticleSystem Smoke => smoke;

        public static bool TryFindSummit(Terrain[] terrains, out Vector3 summit)
        {
            summit = default;
            // Read-only placement for the authored R16 crater. Retain the old vista
            // selection when the scene has not yet been rebuilt from the revised tiles.
            foreach (var terrain in terrains)
            {
                if (terrain == null || terrain.terrainData == null) continue;
                var p=terrain.transform.position;var s=terrain.terrainData.size;
                if(600<p.x||628>p.x+s.x||1624<p.z||1624>p.z+s.z)continue;
                float floor=terrain.SampleHeight(new Vector3(600,0,1624))+p.y;
                float rim=terrain.SampleHeight(new Vector3(628,0,1624))+p.y;
                if(Mathf.Abs(floor-126)<1&&rim>floor+20)
                {summit=new Vector3(600,floor,1624);return true;}
            }
            float peak = float.NegativeInfinity;
            foreach (var terrain in terrains)
            {
                if (terrain == null || terrain.terrainData == null) continue;
                var origin = terrain.transform.position;
                var size = terrain.terrainData.size;
                for (float x = origin.x + 8; x < origin.x + size.x; x += 16)
                for (float z = origin.z + 8; z < origin.z + size.z; z += 16)
                {
                    // Existing MenuVista volcanic region, not a new world placement.
                    if (x > 1650 || z < 1420) continue;
                    var point = new Vector3(x, 0, z);
                    point.y = terrain.SampleHeight(point) + origin.y;
                    if (point.y > peak) { peak = point.y; summit = point; }
                }
            }
            return !float.IsNegativeInfinity(peak);
        }

        public bool InitializeAt(Vector3 summit)
        {
            if (Ready) return true;
            if (attemptedShader) return false;
            attemptedShader = true;
            var shader = Resources.Load<Shader>("CovenantVolcanicPlume");
            if (shader == null || !shader.isSupported) return false;
            noise = MakeNoise();
            sphere = MakeSphere();
            lavaMaterial = MaterialFor(shader, 0, "Molten ejecta");
            flameMaterial = MaterialFor(shader, 1, "Procedural flame");
            smokeMaterial = MaterialFor(shader, 2, "Volcanic smoke");
            plume = new GameObject("Volcanic plume (procedural)");
            plume.transform.SetParent(transform, false);
            plume.transform.position = summit + Vector3.up * 2;
            craterLights[0]=CreateGlow("Central molten crater",new Vector3(0,2,0),new Color(1,.26f,.045f),42);
            craterLights[1]=CreateGlow("West glowing vent",new Vector3(-6,1,-2),new Color(1,.12f,.02f),24);
            craterLights[2]=CreateGlow("East glowing vent",new Vector3(5,1,4),new Color(1,.37f,.065f),24);
            UpdateGlow();
            lava = MakeEmitter("Lava geometry", lavaMaterial, true, 8, 96, 1.6f, 4.2f, .35f, 1.8f, 10, 22, .9f);
            flames = MakeEmitter("Alpha flame planes", flameMaterial, false, 12, 80, .5f, 1.6f, 3, 8, 2, 8, .1f);
            smoke = MakeEmitter("Alpha smoke spheres", smokeMaterial, true, 4, 112, 12, 23, 6, 12, 3.5f, 7, 0);
            var resize = smoke.sizeOverLifetime;
            resize.enabled = true;
            resize.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0,.38f),new Keyframe(.18f,.85f),new Keyframe(1,2.5f)));
            var turbulence = smoke.noise;
            turbulence.enabled = true; turbulence.strength = 1.7f; turbulence.frequency = .12f; turbulence.scrollSpeed = .25f; turbulence.octaveCount = 1;
            SetFade(lava, 1, 1, 1);
            SetFade(flames, 0, .95f, 0);
            SetFade(smoke, 0, .62f, 0);
            climate = FindFirstObjectByType<ClimateDirector>();
            foreach (var ps in new[]{lava,flames,smoke}) ps.Play();
            return true;
        }

        Light CreateGlow(string label,Vector3 offset,Color colour,float range)
        {
            var obj=new GameObject(label);
            obj.transform.SetParent(plume.transform,false);
            obj.transform.localPosition=offset;
            var light=obj.AddComponent<Light>();
            light.type=LightType.Point;light.color=colour;light.range=range;
            light.shadows=LightShadows.None;light.renderMode=LightRenderMode.Auto;
            return light;
        }
        void UpdateGlow()
        {
            for(int i=0;i<craterLights.Length;i++)
            {
                var light=craterLights[i];if(light==null)continue;
                float baseIntensity=i==0?2.4f:1.35f;
                float pulse=.69f+.2f*Mathf.PerlinNoise(visualTime*.7f+i*12,3)+.11f*Mathf.Sin(visualTime*3+i*2);
                light.intensity=baseIntensity*Mathf.Clamp01(pulse);
                Vector3 p=light.transform.position;
                lightPositions[i]=new Vector4(p.x,p.y,p.z,light.range);
                Color energy=light.color*light.intensity;
                lightRadiance[i]=new Vector4(energy.r,energy.g,energy.b,0);
            }
            smokeMaterial.SetVectorArray("_CraterLights",lightPositions);
            smokeMaterial.SetVectorArray("_CraterRadiance",lightRadiance);
        }
        Material MaterialFor(Shader shader, float mode, string label)
        {
            var material = new Material(shader) { name = label };
            material.SetTexture("_Noise", noise);
            material.SetFloat("_Mode", mode);
            material.SetFloat("_ZWrite", mode == 0 ? 1 : 0);
            material.SetFloat("_Cull", mode == 1 ? (float)CullMode.Off : (float)CullMode.Back);
            material.SetFloat("_SrcBlend", mode == 0 ? (float)BlendMode.One : (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", mode == 0 ? (float)BlendMode.Zero : (float)BlendMode.OneMinusSrcAlpha);
            material.renderQueue = mode == 0 ? 2450 : 3000;
            return material;
        }

        ParticleSystem MakeEmitter(string label, Material material, bool mesh, float rate, int cap,
            float lifeMin,float lifeMax,float minSize,float maxSize,float speedMin,float speedMax,float gravity)
        {
            var go = new GameObject(label);
            go.SetActive(false);
            go.transform.SetParent(plume.transform, false);
            go.transform.localRotation = Quaternion.Euler(-90,0,0);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false; main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = cap;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);
            main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin,speedMax);
            main.gravityModifier = gravity;
            main.startColor = Color.white;
            main.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            main.cullingMode = ParticleSystemCullingMode.Automatic;
            var emission = ps.emission; emission.rateOverTime = rate;
            var shape = ps.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = label == "Lava geometry" ? 27 : 13; shape.radius = 3;
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = mesh ? ParticleSystemRenderMode.Mesh : ParticleSystemRenderMode.Billboard;
            if (mesh) renderer.mesh = sphere;
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sortMode = ParticleSystemSortMode.Distance;
            renderer.SetActiveVertexStreams(new List<ParticleSystemVertexStream>{
                ParticleSystemVertexStream.Position,ParticleSystemVertexStream.Normal,ParticleSystemVertexStream.Color,ParticleSystemVertexStream.UV
            });
            go.SetActive(true);
            return ps;
        }
        static void SetFade(ParticleSystem ps,float start,float middle,float end)
        {
            var gradient = new Gradient();
            gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
                new[]{new GradientAlphaKey(start,0),new GradientAlphaKey(middle,.18f),new GradientAlphaKey(middle,.65f),new GradientAlphaKey(end,1)});
            var fade = ps.colorOverLifetime; fade.enabled = true; fade.color = gradient;
        }

        void Update()
        {
            if (!Ready)
            {
                if (attemptedShader || Time.unscaledTime < nextSearch) return;
                nextSearch = Time.unscaledTime + 2;
                if (TryFindSummit(GetComponentsInChildren<Terrain>(true),out var summit)) InitializeAt(summit);
                return;
            }
            // Menu animation is presentation only. Ordinary simulation obeys scaled game time.
            visualTime += MenuPresentation ? Time.unscaledDeltaTime : Time.deltaTime;
            UpdateGlow();
            if (climate == null) climate = FindFirstObjectByType<ClimateDirector>();
            float angle = climate != null ? climate.Current.WindDirection * Mathf.Deg2Rad : 0;
            float speed = climate != null ? Mathf.Clamp(climate.Current.WindSpeed,0,30) : 0;
            var wind = new Vector2(Mathf.Sin(angle),Mathf.Cos(angle)) * speed;
            var velocity = smoke.velocityOverLifetime; velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = wind.x * .48f; velocity.y = 0; velocity.z = wind.y * .48f;
            var flameVelocity = flames.velocityOverLifetime; flameVelocity.enabled = true;
            flameVelocity.space = ParticleSystemSimulationSpace.World; flameVelocity.x = wind.x * .13f; flameVelocity.z = wind.y * .13f;
            var sun = RenderSettings.sun;
            Vector3 direction = sun != null ? -sun.transform.forward : Vector3.up;
            Color light = sun != null ? sun.color * Mathf.Clamp(sun.intensity,0,2) : Color.white * .3f;
            foreach (var ps in new[]{lava,flames,smoke})
            {
                var main = ps.main; main.useUnscaledTime = MenuPresentation;
            }
            foreach (var material in new[]{lavaMaterial,flameMaterial,smokeMaterial})
            {
                material.SetFloat("_PlumeTime",visualTime);
                material.SetVector("_SunDirection",new Vector4(direction.x,direction.y,direction.z,0));
                material.SetColor("_SunColour",light);
                material.SetColor("_AmbientColour",RenderSettings.ambientSkyColor);
            }
        }

        static Texture2D MakeNoise()
        {
            const int size = 128;
            var t = new Texture2D(size,size,TextureFormat.RGBA32,false,true) { name="Generated periodic volcano noise",wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Bilinear };
            var pixels = new Color32[size*size];
            for(int y=0;y<size;y++) for(int x=0;x<size;x++)
            {
                float u=x/(float)size,v=y/(float)size;
                float n=0, amplitude=.55f;
                for(int octave=0;octave<4;octave++)
                {
                    float f=4*(1<<octave);
                    float a=Mathf.PerlinNoise(u*f+13,v*f+29);
                    float b=Mathf.PerlinNoise((u-1)*f+13,v*f+29);
                    float c=Mathf.PerlinNoise(u*f+13,(v-1)*f+29);
                    float d=Mathf.PerlinNoise((u-1)*f+13,(v-1)*f+29);
                    n+=Mathf.Lerp(Mathf.Lerp(a,b,u),Mathf.Lerp(c,d,u),v)*amplitude;
                    amplitude*=.5f;
                }
                byte value=(byte)Mathf.RoundToInt(Mathf.Clamp01(n)*255);
                pixels[y*size+x]=new Color32(value,value,value,value);
            }
            t.SetPixels32(pixels); t.Apply(false,true);return t;
        }
        static Mesh MakeSphere()
        {
            const int rings=8, sides=12;
            var vertices=new List<Vector3>();var uv=new List<Vector2>();var indices=new List<int>();
            for(int y=0;y<=rings;y++) for(int x=0;x<=sides;x++)
            {
                float theta=Mathf.PI*y/rings, phi=2*Mathf.PI*x/sides;
                vertices.Add(new Vector3(Mathf.Sin(theta)*Mathf.Cos(phi),Mathf.Cos(theta),Mathf.Sin(theta)*Mathf.Sin(phi))*.5f);
                uv.Add(new Vector2(x/(float)sides,y/(float)rings));
            }
            for(int y=0;y<rings;y++) for(int x=0;x<sides;x++)
            {
                int a=y*(sides+1)+x,b=a+sides+1;
                if(y>0){indices.Add(a);indices.Add(a+1);indices.Add(b);}
                if(y<rings-1){indices.Add(a+1);indices.Add(b+1);indices.Add(b);}
            }
            var mesh=new Mesh {name="Low cost plume sphere"};
            mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetTriangles(indices,0);
            var normals=new Vector3[vertices.Count];for(int i=0;i<normals.Length;i++)normals[i]=vertices[i].normalized;
            mesh.normals=normals;mesh.RecalculateBounds();return mesh;
        }
        void OnDisable()
        {
            if(Ready) foreach(var ps in new[]{lava,flames,smoke}) if(ps!=null)ps.Pause();
        }
        void OnEnable()
        {
            if(Ready) foreach(var ps in new[]{lava,flames,smoke}) if(ps!=null)ps.Play();
        }
        void OnDestroy()
        {
            if(plume!=null) Destroy(plume);
            if(sphere!=null) Destroy(sphere);
            if(noise!=null) Destroy(noise);
            foreach(var material in new[]{lavaMaterial,flameMaterial,smokeMaterial}) if(material!=null)Destroy(material);
        }
    }
}
