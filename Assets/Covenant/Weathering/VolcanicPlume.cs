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
        Mesh sphere, glowSphere;
        Texture2D noise;
        Material lavaMaterial, flameMaterial, smokeMaterial, innerGlowMaterial, outerGlowMaterial;
        ParticleSystem lava, flames, smoke, ashCanopy;
        const int CanopyCapacity=72, ColumnCapacity=224;
        const int OriginalLavaDensity=9, OriginalFlameDensity=12;
        const float SmokeRate=8.5f, SmokeDiscRadius=19;
        const float CoreUpdraftSpeed=17, VentRadius=SmokeDiscRadius;
        readonly ParticleSystem.Particle[] columnParticles=new ParticleSystem.Particle[ColumnCapacity];
        readonly ParticleSystem.Particle[] canopyParticles = new ParticleSystem.Particle[CanopyCapacity];
        ParticleSystem[] emitters=System.Array.Empty<ParticleSystem>();
        Material[] materials=System.Array.Empty<Material>();
        ClimateDirector climate;
        readonly Light[] craterLights = new Light[3];
        readonly Vector4[] lightPositions = new Vector4[3];
        readonly Vector4[] lightRadiance = new Vector4[3];
        public int CraterLightCount => craterLights.Length;
        float nextSearch, visualTime, nextEruption, smokeDebt;
        int eruptionIndex, smokeIndex, ejectaIndex;
        Terrain[] ventTerrains=System.Array.Empty<Terrain>();
        bool attemptedShader;
        public bool MenuPresentation { get; set; }
        public bool Ready => plume != null;
        public ParticleSystem Lava => lava;
        public ParticleSystem Flames => flames;
        public ParticleSystem Smoke => smoke;
        public ParticleSystem AshCanopy => ashCanopy;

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
            glowSphere=MakeSphere(20,32);
            lavaMaterial = MaterialFor(shader, 0, "Molten ejecta");
            flameMaterial = MaterialFor(shader, 1, "Procedural flame");
            smokeMaterial = MaterialFor(shader, 2, "Volcanic ash");
            // Optical material properties, not regional colour rules. Any particle material can contribute these.
            smokeMaterial.SetFloat("_MediumExtinction",.028f);
            smokeMaterial.SetColor("_MediumAlbedo",new Color(.10f,.087f,.075f,1));
            innerGlowMaterial=MaterialFor(shader,3,"Near-crater atmospheric glow");
            outerGlowMaterial=MaterialFor(shader,3,"Broad volcanic haze glow");
            materials=new[]{lavaMaterial,flameMaterial,smokeMaterial,innerGlowMaterial,outerGlowMaterial};
            plume = new GameObject("Volcanic plume (procedural)");
            plume.transform.SetParent(transform, false);
            plume.transform.position = summit + Vector3.up * 2;
            craterLights[0]=CreateGlow("Central molten crater",new Vector3(0,2,0),new Color(1,.26f,.045f),68);
            craterLights[1]=CreateGlow("West glowing vent",new Vector3(-6,1,-2),new Color(1,.12f,.02f),36);
            craterLights[2]=CreateGlow("East glowing vent",new Vector3(5,1,4),new Color(1,.37f,.065f),36);
            CreateAtmosphere("Inner incandescent haze",innerGlowMaterial,new Vector3(0,28,0),100);
            CreateAtmosphere("Outer illuminated atmosphere",outerGlowMaterial,new Vector3(0,58,0),176);
            UpdateGlow();
            lava = MakeEmitter("Lava geometry", lavaMaterial, true, 0, 120, 6, 8, 2.4f, 5.8f, 0, 0, 1f);
            var lavaShape=lava.shape;lavaShape.enabled=false;
            var impacts=lava.collision;impacts.enabled=true;impacts.type=ParticleSystemCollisionType.World;
            impacts.mode=ParticleSystemCollisionMode.Collision3D;impacts.quality=ParticleSystemCollisionQuality.Medium;
            impacts.collidesWith=~0;impacts.enableDynamicColliders=false;impacts.sendCollisionMessages=false;
            impacts.dampen=.97f;impacts.bounce=.025f;impacts.lifetimeLoss=.15f;impacts.radiusScale=.32f;impacts.maxCollisionShapes=32;
            flames = MakeEmitter("Alpha flame planes", flameMaterial, false, 0, 80, .5f, 1.6f, 3, 8, 2, 8, .1f);
            smoke = MakeEmitter("Alpha smoke spheres", smokeMaterial, true, 0, ColumnCapacity, 20, 24, 14, 22, 7, 11, 0);
            // At 8.5/s, even the longest 24s lifetime means <=204 live particles, below the cap.
            var continuous=smoke.main;continuous.cullingMode=ParticleSystemCullingMode.AlwaysSimulate;
            var smokeShape=smoke.shape;smokeShape.enabled=false; // manual circular surface emission below
            ventTerrains=GetComponentsInChildren<Terrain>(true);
            nextEruption=visualTime+EruptionInterval(0);
            // This second system is the broad suspended ash canopy, not additional fire.
            ashCanopy=MakeEmitter("Suspended volcanic ash canopy",smokeMaterial,true,1.6f,CanopyCapacity,28,44,24,38,1.2f,2.4f,0);
            ashCanopy.transform.localPosition=Vector3.up*120;
            var canopyMain=ashCanopy.main;canopyMain.cullingMode=ParticleSystemCullingMode.AlwaysSimulate;
            var canopyEmission=ashCanopy.emission;canopyEmission.rateOverTime=0;
            smoke.gameObject.AddComponent<AtmosphericMediumSource>();
            ashCanopy.gameObject.AddComponent<AtmosphericMediumSource>();
            var canopyShape=ashCanopy.shape;canopyShape.radius=12;canopyShape.angle=22;
            var canopyResize=ashCanopy.sizeOverLifetime;canopyResize.enabled=true;
            canopyResize.size=new ParticleSystem.MinMaxCurve(1,new AnimationCurve(new Keyframe(0,.65f),new Keyframe(.25f,1.65f),new Keyframe(1,2.7f)));
            var canopyNoise=ashCanopy.noise;canopyNoise.enabled=true;canopyNoise.strength=.65f;
            canopyNoise.frequency=.06f;canopyNoise.scrollSpeed=.13f;canopyNoise.octaveCount=1;
            emitters=new[]{lava,flames,smoke,ashCanopy};
            var resize = smoke.sizeOverLifetime;
            resize.enabled = true;
            resize.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0,.43f),new Keyframe(.34f,1.0f),new Keyframe(.68f,2.6f),new Keyframe(1,3.4f)));
            var turbulence = smoke.noise;
            turbulence.enabled = true; turbulence.strength = .65f; turbulence.frequency = .12f; turbulence.scrollSpeed = .25f; turbulence.octaveCount = 1;
            SetFade(lava, 1, 1, 1);
            SetFade(flames, 0, .95f, 0);
            SetFade(smoke, .45f, .92f, 0);
            SetFade(ashCanopy,0,.87f,0);
            climate = FindFirstObjectByType<ClimateDirector>();
            foreach (var ps in emitters) ps.Play();
            return true;
        }

        void CreateAtmosphere(string label,Material material,Vector3 offset,float diameter)
        {
            var obj=new GameObject(label);
            obj.transform.SetParent(plume.transform,false);
            obj.transform.localPosition=offset;obj.transform.localScale=Vector3.one*diameter;
            obj.AddComponent<MeshFilter>().sharedMesh=glowSphere;
            material.SetVector("_GlowCentre",obj.transform.position);
            material.SetFloat("_GlowRadius",diameter*.5f);
            var renderer=obj.AddComponent<MeshRenderer>();renderer.sharedMaterial=material;
            renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
            renderer.lightProbeUsage=LightProbeUsage.Off;renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
        }

        // Presentation-time eruption cadence; deterministic per sequence, no wall-clock or shared RNG.
        public static float EruptionInterval(int index)
        {
            uint h=unchecked((uint)index+0x9e3779b9u);
            unchecked {h^=h>>16;h*=0x7feb352du;h^=h>>15;h*=0x846ca68bu;h^=h>>16;}
            return 3f+4f*((h&0xffffu)/65535f);
        }
        public static int EruptionParticleCount(int index,int original)
        {
            // Cumulative rational rounding preserves exactly 60% over groups of five eruptions.
            long i=index,amount=3L*original;
            return (int)(((i+1)*amount)/5-(i*amount)/5);
        }
        void UpdateEruptions()
        {
            if(visualTime<nextEruption)return;
            EmitMagma(EruptionParticleCount(eruptionIndex,OriginalLavaDensity));
            flames.Emit(EruptionParticleCount(eruptionIndex,OriginalFlameDensity));
            eruptionIndex++;
            nextEruption=visualTime+EruptionInterval(eruptionIndex);
        }
        public static Vector2 SmokeDiscOffset(int index)
        {
            // Independent low-discrepancy radial and angular sequences sample the whole disc,
            // not a rim-only ring or one emitter's central jet.
            float radius=SmokeDiscRadius*Mathf.Sqrt(Mathf.Repeat((index+1)*.754877666f,1));
            float angle=Mathf.Repeat((index+1)*.381966011f,1)*Mathf.PI*2;
            return new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*radius;
        }
        bool TryGroundHeight(Vector3 p,out float y)
        {
            foreach(var terrain in ventTerrains)
            {
                if(terrain==null||terrain.terrainData==null)continue;
                var origin=terrain.transform.position;var size=terrain.terrainData.size;
                if(p.x<origin.x||p.x>origin.x+size.x||p.z<origin.z||p.z>origin.z+size.z)continue;
                y=terrain.SampleHeight(p)+origin.y;return true;
            }
            y=0;return false;
        }
        Vector3 CraterSurface(Vector2 offset)
        {
            Vector3 p=plume.transform.position+new Vector3(offset.x,0,offset.y);
            if(TryGroundHeight(p,out float y))p.y=y+2;
            return p;
        }

        // Analytic arc from the vent to the sampled outside edge. The original terrain is read-only.
        public static Vector3 BallisticVelocity(Vector3 start,Vector3 destination,float apex,float gravity,out float flightSeconds)
        {
            gravity=Mathf.Max(.1f,gravity);
            apex=Mathf.Max(Mathf.Max(start.y,destination.y)+.1f,apex);
            float up=Mathf.Sqrt(2*(apex-start.y)/gravity);
            float down=Mathf.Sqrt(2*(apex-destination.y)/gravity);
            flightSeconds=up+down;
            Vector3 horizontal=(destination-start)/flightSeconds;
            horizontal.y=gravity*up;
            return horizontal;
        }
        void EmitMagma(int count)
        {
            Vector3 source=plume.transform.position;
            float gravity=Mathf.Max(.1f,-Physics.gravity.y);
            for(int i=0;i<count;i++)
            {
                float phase=Mathf.Repeat((ejectaIndex++ +1)*.381966011f,1)*Mathf.PI*2;
                Vector3 radial=new Vector3(Mathf.Cos(phase),0,Mathf.Sin(phase));
                float rimRadius=27,rimY=source.y;
                bool found=false;
                // Read the actual rim for this direction, rather than assuming every side is 27m.
                for(float r=15;r<=36;r+=.5f)
                    if(TryGroundHeight(source+radial*r,out float y)&&(!found||y>rimY))
                    {rimRadius=r;rimY=y;found=true;}
                Vector3 target=source+radial*(rimRadius+2.5f);
                if(TryGroundHeight(target,out float ground))target.y=ground+1.25f;
                Vector3 start=source+radial*.5f;
                float apex=Mathf.Max(rimY,target.y)+14;
                Vector3 velocity=BallisticVelocity(start,target,apex,gravity,out float travel);
                lava.Emit(new ParticleSystem.EmitParams{position=start,velocity=velocity,
                    startLifetime=travel+2,applyShapeToPosition=false},1);
            }
        }

        void EmitContinuousSmoke(float dt)
        {
            if(dt<=0)return;
            smokeDebt=Mathf.Min(2,smokeDebt+SmokeRate*dt);
            while(smokeDebt>=1)
            {
                smokeDebt-=1;
                if(smoke.particleCount>=ColumnCapacity)continue;
                int index=smokeIndex++;if(smokeIndex>=4096)smokeIndex=0;
                var emit=new ParticleSystem.EmitParams{
                    position=CraterSurface(SmokeDiscOffset(index)),
                    velocity=Vector3.up*Mathf.Lerp(7,11,Mathf.Repeat(index*.618033988f,1)),
                    applyShapeToPosition=false
                };
                smoke.Emit(emit,1);
            }
        }

        // Both the rising column and its umbrella use the same regional thermal wind field.
        void MoveWithAir(ParticleSystem system,ParticleSystem.Particle[] buffer,AtmosphericColumn column,float dt)
        {
            if(system==null||dt<=0)return;
            int count=system.GetParticles(buffer);
            float blend=1-Mathf.Exp(-2.4f*Mathf.Clamp(dt,0,.1f));
            for(int i=0;i<count;i++)
            {
                var particle=buffer[i];
                Vector3 flow=column.ThermalAirflow(particle.position,plume.transform.position,CoreUpdraftSpeed,VentRadius);
                particle.velocity=Vector3.Lerp(particle.velocity,flow,blend);
                buffer[i]=particle;
            }
            system.SetParticles(buffer,count);
        }
        void UpdateColumn(WeatherState weather,float dt)
        {
            if(dt<=0)return;
            var column=new AtmosphericColumn(weather);
            float climb=column.InversionHeight/CoreUpdraftSpeed;
            Vector2 bend=column.Wind*(climb*.45f);
            ashCanopy.transform.position=plume.transform.position+new Vector3(bend.x,column.InversionHeight-6,bend.y);
            // Don't spawn the umbrella before a rising visible column can reach it.
            var emission=ashCanopy.emission;
            int count=smoke.GetParticles(columnParticles);
            bool reached=false;
            for(int i=0;i<count;i++)if(columnParticles[i].position.y>=plume.transform.position.y+column.InversionHeight*.80f){reached=true;break;}
            if(reached)canopyReached=true;
            emission.rateOverTime=canopyReached?1.6f:0;
            MoveWithAir(smoke,columnParticles,column,dt);
            MoveWithAir(ashCanopy,canopyParticles,column,dt);
        }
        bool canopyReached;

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
            float daylight=RenderSettings.sun!=null?Mathf.Clamp01(RenderSettings.sun.intensity):0;
            float brightness=Mathf.Lerp(1,.62f,daylight)*(.85f+.15f*Mathf.Sin(visualTime*1.6f));
            innerGlowMaterial.SetColor("_GlowColour",new Color(1,.18f,.025f,.26f*brightness));
            outerGlowMaterial.SetColor("_GlowColour",new Color(1,.21f,.045f,.105f*brightness));
        }
        Material MaterialFor(Shader shader, float mode, string label)
        {
            var material = new Material(shader) { name = label };
            material.SetTexture("_Noise", noise);
            material.SetFloat("_Mode", mode);
            material.SetFloat("_ZWrite", mode == 0 ? 1 : 0);
            material.SetFloat("_Cull", mode == 1 ? (float)CullMode.Off : (float)CullMode.Back);
            material.SetFloat("_SrcBlend", mode == 0 ? (float)BlendMode.One : (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", mode == 0 ? (float)BlendMode.Zero : mode==3 ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            material.renderQueue = mode == 0 ? 2450 : mode==3 ? 3001 : 3000;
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
            float dt=MenuPresentation?Time.unscaledDeltaTime:Time.deltaTime;
            visualTime += dt;
            if(dt>0){UpdateEruptions();EmitContinuousSmoke(dt);}
            UpdateGlow();
            if (climate == null) climate = FindFirstObjectByType<ClimateDirector>();
            WeatherState weather=climate!=null?climate.Current:new WeatherState{Hour=9,Temperature=18,CloudCover=.35f,WindSpeed=3.5f,WindDirection=45};
            UpdateColumn(weather,dt);
            Vector2 wind=new AtmosphericColumn(weather).Wind;
            var flameVelocity = flames.velocityOverLifetime; flameVelocity.enabled = true;
            flameVelocity.space = ParticleSystemSimulationSpace.World; flameVelocity.x = wind.x * .13f; flameVelocity.z = wind.y * .13f;
            var sun = RenderSettings.sun;
            Vector3 direction = sun != null ? -sun.transform.forward : Vector3.up;
            Color light = sun != null ? sun.color * Mathf.Clamp(sun.intensity,0,2) : Color.white * .3f;
            foreach (var ps in emitters)
            {
                var main = ps.main; main.useUnscaledTime = MenuPresentation;
            }
            foreach (var material in materials)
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
        static Mesh MakeSphere(int rings=8,int sides=12)
        {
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
            if(Ready) foreach(var ps in emitters) if(ps!=null)ps.Pause();
        }
        void OnEnable()
        {
            if(Ready) foreach(var ps in emitters) if(ps!=null)ps.Play();
        }
        void OnDestroy()
        {
            if(plume!=null) Destroy(plume);
            if(sphere!=null) Destroy(sphere);
            if(glowSphere!=null) Destroy(glowSphere);
            if(noise!=null) Destroy(noise);
            foreach(var material in materials) if(material!=null)Destroy(material);
        }
    }
}
