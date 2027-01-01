using System;
using System.Collections.Generic;
using Covenant.Climate;
using Covenant.Performance;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Covenant.Weathering
{
    /// <summary>Presentation-only, world-anchored wear and camera-local debris. Never changes authored locations or colliders.</summary>
    public sealed partial class WorldLivedIn : MonoBehaviour
    {
        const int Radius = 6;
        const float Cell = 6f;
        static readonly int WetnessId = Shader.PropertyToID("_CovenantWetness");
        static readonly int RainWetnessId = Shader.PropertyToID("_CovenantRainWetness");
        static readonly int RainPuddlesId = Shader.PropertyToID("_CovenantRainPuddles");
        static readonly int SnowId = Shader.PropertyToID("_CovenantSnow");
        static readonly int PuddleId = Shader.PropertyToID("_CovenantPuddles");
        const float WeatherRadius = 112f, WeatherCell = 16f;
        readonly List<Vector3> weatherNormals = new List<Vector3>();
        Mesh weatherMesh;
        MeshRenderer weatherRenderer;
        int weatherX = int.MinValue, weatherZ = int.MinValue;
        float snowpack, puddles, rainWetness, rainPuddles;
        readonly Dictionary<Material, Material> weathered = new Dictionary<Material, Material>();
        readonly Dictionary<Renderer, Material[]> originals = new Dictionary<Renderer, Material[]>();
        readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>();
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<Color> colors = new List<Color>();
        readonly List<int> triangles = new List<int>();
        MobilePerformance performance;
        ClimateDirector climate;
        Terrain[] terrains;
        MeshCollider[] structures;
        ParticleSystem leaves, stones, flyingLeaves, sand, dust;
        Mesh groundMesh, leafMesh, stoneMesh, vineMesh;
        Material groundMaterial;
        int cellX = int.MinValue, cellZ = int.MinValue;
        PerformanceTier tier;
        float wetness, next, airClock, leafDebt, sandDebt, dustDebt;
        bool ready;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install()
        {
            SceneManager.sceneLoaded -= Loaded;
            SceneManager.sceneLoaded += Loaded;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void CatchExistingWorld()
        {
            for (int i=0;i<SceneManager.sceneCount;i++)
            {
                Scene scene=SceneManager.GetSceneAt(i);
                if(scene.isLoaded) Loaded(scene,LoadSceneMode.Additive);
            }
        }

        static void Loaded(Scene scene, LoadSceneMode mode)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name != "Trivium World") continue;
                WorldClimateBinding.Ensure(root);
                if (root.GetComponent<WorldLivedIn>() == null) root.AddComponent<WorldLivedIn>();
                if (root.GetComponent<WorldGrass>() == null) root.AddComponent<WorldGrass>();
                if (root.GetComponent<SurfaceBounceField>() == null) root.AddComponent<SurfaceBounceField>();
                if (root.GetComponent<WorldLighting>() == null) root.AddComponent<WorldLighting>();
                if (root.GetComponent<VolcanicPlume>() == null) root.AddComponent<VolcanicPlume>();
                return;
            }
        }

        void Start()
        {
            // Prefer the existing adaptive budget. Otherwise follow actual Unity quality settings.
            performance = FindFirstObjectByType<MobilePerformance>();
            climate = FindFirstObjectByType<ClimateDirector>();
            terrains = GetComponentsInChildren<Terrain>(true);
            structures = GetComponentsInChildren<MeshCollider>(true);
            if (terrains.Length == 0) return;
            InitializeTerrainWeather();
            Shader wall = Resources.Load<Shader>("CovenantBuildingWear");
            Shader ground = Resources.Load<Shader>("CovenantGroundWear");
            Shader particle = Resources.Load<Shader>("CovenantDebris");
            if (wall != null && wall.isSupported) ApplyBuildings(wall);
            if (ground != null && ground.isSupported)
            {
                groundMaterial = Own(new Material(ground));
                var obj = new GameObject("Ground wear (streamed)");
                obj.transform.SetParent(transform, false);
                var filter = obj.AddComponent<MeshFilter>();
                groundMesh = Own(new Mesh { name = "Ground wear", indexFormat = IndexFormat.UInt32 });
                groundMesh.MarkDynamic();
                filter.sharedMesh = groundMesh;
                var renderer = obj.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = groundMaterial;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = true;
            }
            if (particle != null && particle.isSupported)
            {
                leafMesh = Own(MakeLeafMesh());
                stoneMesh = Own(MakeStoneMesh());
                var leafMaterial = ParticleMaterial(particle, "Leaf");
                var rockMaterial = ParticleMaterial(particle, "Stone");
                Shader foliage = Resources.Load<Shader>("CovenantVineLeaves");
                if (foliage != null && foliage.isSupported)
                {
                    var material = Own(new Material(foliage) { name="Climbing foliage", mainTexture=leafMaterial.mainTexture });
                    var obj = new GameObject("Raised climbing foliage (streamed)");
                    obj.transform.SetParent(transform,false);
                    vineMesh = Own(new Mesh {name="Climbing foliage",indexFormat=IndexFormat.UInt32});
                    vineMesh.MarkDynamic();
                    obj.AddComponent<MeshFilter>().sharedMesh=vineMesh;
                    var renderer=obj.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial=material;
                    renderer.shadowCastingMode=ShadowCastingMode.Off;
                }
                var dustMaterial = ParticleMaterial(particle, "Dust");
                leaves = CreateParticles("Settled leaves", leafMaterial, leafMesh, 1000, true);
                stones = CreateParticles("Settled pebbles", rockMaterial, stoneMesh, 1000, true);
                flyingLeaves = CreateParticles("Windblown leaves", leafMaterial, leafMesh, 64, false);
                sand = CreateParticles("Airborne sand", dustMaterial, null, 96, false);
                dust = CreateParticles("Airborne dust", dustMaterial, null, 64, false);
                ConfigureMovingParticles(flyingLeaves, sand, dust);
                InitializeSettlementAir(particle);
            }
            InitializeFire();
            tier = CurrentTier();
            ConfigureTier();
            ready = true;
        }

        void ApplyBuildings(Shader shader)
        {
            foreach (var renderer in GetComponentsInChildren<MeshRenderer>(true))
            {
                var materials = renderer.sharedMaterials;
                Material[] source = null;
                bool changed = false;
                for (int i = 0; i < materials.Length; i++)
                {
                    Material original = materials[i];
                    if (original == null || !WorldWearPolicy.EligibleMaterial(original.name)) continue;
                    if (!weathered.TryGetValue(original, out Material worn))
                    {
                        worn = Own(new Material(original) { name = original.name, enableInstancing = true });
                        WorldWearPolicy.Configure(worn, shader);
                        weathered.Add(original, worn);
                    }
                    if(source==null)source=(Material[])materials.Clone();
                    materials[i] = worn;
                    changed = true;
                }
                if (changed)
                {
                    originals.Add(renderer, source);
                    renderer.sharedMaterials = materials;
                }
            }
        }

        T Own<T>(T asset) where T : UnityEngine.Object { owned.Add(asset); return asset; }

        PerformanceTier CurrentTier()
        {
            string name = QualitySettings.names[QualitySettings.GetQualityLevel()];
            PerformanceTier cap = name == "Very Low" || name == "Low" ? PerformanceTier.Low :
                name == "High" || name == "Very High" || name == "Ultra" ? PerformanceTier.High : PerformanceTier.Balanced;
            return performance == null ? cap : WorldWearPolicy.EffectiveTier(cap, performance.Tier);
        }

        void ConfigureTier()
        {
            weatherX=weatherZ=int.MinValue;
            Shader.SetGlobalFloat("_CovenantDetailTier",(int)tier);
            QualitySettings.shadowCascades=tier==PerformanceTier.Low?0:2;
            QualitySettings.shadowDistance=tier==PerformanceTier.Low?20:tier==PerformanceTier.Balanced?40:65;
            QualitySettings.streamingMipmapsActive=true;
            QualitySettings.streamingMipmapsMemoryBudget=tier==PerformanceTier.Low?128:tier==PerformanceTier.Balanced?256:384;
            SetBudget(flyingLeaves, WorldWearPolicy.LeafBudget(tier));
            SetBudget(sand, WorldWearPolicy.SandBudget(tier));
            SetBudget(dust, WorldWearPolicy.DustBudget(tier));
            ConfigureSettlementAirTier();
            ConfigureFireTier();
        }

        static void SetBudget(ParticleSystem ps, int budget)
        {
            if (ps == null) return;
            ps.Clear();
            var main = ps.main;
            main.maxParticles = Mathf.Max(1, budget);
            if (budget == 0) ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            else ps.Play();
        }

        void Update()
        {
            if (!ready) return;
            WeatherState weather = climate != null ? climate.Current : new WeatherState { WindSpeed = 3.5f, WindDirection = 45 };
            float dt = Time.deltaTime;
            AdvanceSurfaceWeather(weather, dt);
            Camera camera = Camera.main;
            if (camera == null) return;
            Vector3 centre = camera.transform.position;
            UpdateTerrainWeather(centre);

            if (Time.unscaledTime >= next)
            {
                next = Time.unscaledTime + .5f;
                // Both position and quality can change, but the ground wear doesn't depend on quality.
                PerformanceTier nextTier = CurrentTier();
                bool changed = nextTier != tier;
                if (changed) { tier = nextTier; ConfigureTier(); }
                int x = Mathf.FloorToInt(centre.x / Cell), z = Mathf.FloorToInt(centre.z / Cell);
                if (cellX == int.MinValue || Mathf.Abs(x-cellX) >= 2 || Mathf.Abs(z-cellZ) >= 2 || changed)
                {
                    cellX = x; cellZ = z; RebuildNearGround();
                }
            }

            UpdateFire(camera, weather, dt);
            if (dt <= 0f) return;
            airClock += dt;
            if (airClock < .1f) return;
            float elapsed = Mathf.Min(.25f, airClock);
            airClock = 0;
            EmitAir(centre, weather, elapsed);
            EmitSettlementAir(centre, weather, elapsed);
        }

        void AdvanceSurfaceWeather(WeatherState weather, float dt)
        {
            float rain = weather.Precipitation == Precipitation.Rain ? Mathf.Clamp01(weather.Intensity) : 0;
            float snow = weather.Precipitation == Precipitation.Snow ? Mathf.Clamp01(weather.Intensity) : 0;
            // Warm air and rain thaw snow; frozen snow survives clear conditions.
            float meltRate = weather.Temperature > 0 ? Mathf.Clamp(weather.Temperature * .003f, .001f, .04f) + rain * .025f : 0;
            float melted = Mathf.Min(snowpack, meltRate * dt);
            snowpack = Mathf.Clamp01(snowpack + snow * .045f * dt - melted);
            float drying = Mathf.Lerp(.004f, .016f, Mathf.InverseLerp(0, 30, weather.Temperature));
            // Saturate to a damp surface, not a continuous water layer, even during a long storm.
            rainWetness = Mathf.MoveTowards(rainWetness, rain * .85f, dt * (rain > 0 ? .12f : drying));
            wetness = Mathf.Clamp01(wetness + dt * (rain * .10f * (1 - wetness) - (rain > 0 ? 0 : drying)) + melted * .85f);
            // Separate bounded rain pooling from the original snowmelt contribution.
            float rainPoolTarget = .65f * rain * Mathf.InverseLerp(.25f, .75f, rainWetness);
            rainPuddles = Mathf.MoveTowards(rainPuddles, rainPoolTarget, dt * (rain > 0 ? .025f : drying * .8f));
            puddles = Mathf.Clamp01(puddles - dt * (rain > 0 ? 0 : drying * .55f) + melted * .45f);
            PublishWeatherGlobals();
        }

        float publishedWetness=float.NaN,publishedRainWetness=float.NaN,publishedRainPuddles=float.NaN,publishedSnow=float.NaN,publishedPuddles=float.NaN;
        static void PublishWeatherValue(int id,float value,ref float previous)
        {
            if(value==previous)return;
            Shader.SetGlobalFloat(id,value);previous=value;
        }
        void PublishWeatherGlobals()
        {
            PublishWeatherValue(WetnessId,wetness,ref publishedWetness);
            PublishWeatherValue(RainWetnessId,rainWetness,ref publishedRainWetness);
            PublishWeatherValue(RainPuddlesId,rainPuddles,ref publishedRainPuddles);
            PublishWeatherValue(SnowId,snowpack,ref publishedSnow);
            PublishWeatherValue(PuddleId,puddles,ref publishedPuddles);
        }

        void InitializeTerrainWeather()
        {
            var shader = Resources.Load<Shader>("CovenantTerrainWeather");
            if (shader == null || !shader.isSupported) return;
            var obj = new GameObject("Terrain weather (streamed)");
            obj.transform.SetParent(transform, false);
            weatherMesh = Own(new Mesh { name = "Terrain weather surface", indexFormat = IndexFormat.UInt32 });
            weatherMesh.MarkDynamic();
            obj.AddComponent<MeshFilter>().sharedMesh = weatherMesh;
            weatherRenderer = obj.AddComponent<MeshRenderer>();
            weatherRenderer.sharedMaterial = Own(new Material(shader) { name = "Runtime terrain weather" });
            weatherRenderer.shadowCastingMode = ShadowCastingMode.Off;
            weatherRenderer.receiveShadows = true;
            weatherRenderer.enabled = false;
        }

        void UpdateTerrainWeather(Vector3 centre)
        {
            if (weatherRenderer == null) return;
            bool visible = wetness > .001f || snowpack > .001f || puddles > .001f || rainPuddles > .001f;
            if(weatherRenderer.enabled!=visible)weatherRenderer.enabled = visible;
            if (!visible) return;
            int x = Mathf.FloorToInt(centre.x / WeatherCell), z = Mathf.FloorToInt(centre.z / WeatherCell);
            if (x == weatherX && z == weatherZ) return;
            weatherX = x; weatherZ = z;
            RebuildTerrainWeather(new Vector3((x + .5f) * WeatherCell, 0, (z + .5f) * WeatherCell));
        }

        // Sample the existing heightfield without changing terrain layers, textures or colliders.
        // World-anchored coverage and a distance fade hide the bounded mesh's streaming edges.
        void RebuildTerrainWeather(Vector3 centre)
        {
            vertices.Clear(); weatherNormals.Clear(); colors.Clear(); triangles.Clear();
            foreach (var terrain in terrains)
            {
                if (terrain == null || !terrain.isActiveAndEnabled || terrain.terrainData == null) continue;
                var data = terrain.terrainData;
                var origin = terrain.transform.position;
                var size = data.size;
                int last = data.heightmapResolution - 1;
                if (last <= 0 || size.x <= 0 || size.z <= 0) continue;
                float dx = size.x / last, dz = size.z / last;
                if (centre.x + WeatherRadius < origin.x || centre.x - WeatherRadius > origin.x + size.x ||
                    centre.z + WeatherRadius < origin.z || centre.z - WeatherRadius > origin.z + size.z) continue;
                int x0 = Mathf.Clamp(Mathf.FloorToInt((centre.x - WeatherRadius - origin.x) / dx), 0, last);
                int z0 = Mathf.Clamp(Mathf.FloorToInt((centre.z - WeatherRadius - origin.z) / dz), 0, last);
                int x1 = Mathf.Clamp(Mathf.CeilToInt((centre.x + WeatherRadius - origin.x) / dx), 0, last);
                int z1 = Mathf.Clamp(Mathf.CeilToInt((centre.z + WeatherRadius - origin.z) / dz), 0, last);
                if (x1 <= x0 || z1 <= z0) continue;
                // Cosmetic transport need not duplicate the dense terrain tessellation.
                float spacing=tier==PerformanceTier.Low?4:tier==PerformanceTier.Balanced?3:2;
                int stride = Mathf.Max(1, Mathf.CeilToInt(spacing / Mathf.Min(dx, dz)));
                int hx0 = Mathf.Max(0, x0 - stride), hz0 = Mathf.Max(0, z0 - stride);
                int hx1 = Mathf.Min(last, x1 + stride), hz1 = Mathf.Min(last, z1 + stride);
                var heights = data.GetHeights(hx0, hz0, hx1 - hx0 + 1, hz1 - hz0 + 1);
                float H(int a, int b) => heights[Mathf.Clamp(b, hz0, hz1) - hz0, Mathf.Clamp(a, hx0, hx1) - hx0] * size.y;
                int nx = (x1 - x0 + stride - 1) / stride + 1;
                int nz = (z1 - z0 + stride - 1) / stride + 1;
                int first = vertices.Count;
                for (int j = 0; j < nz; j++)
                    for (int i = 0; i < nx; i++)
                    {
                        int a = Mathf.Min(x1, x0 + i * stride), b = Mathf.Min(z1, z0 + j * stride);
                        float h = H(a, b);
                        var n = data.GetInterpolatedNormal(a / (float)last, b / (float)last);
                        float depression = (H(a - stride, b) + H(a + stride, b) + H(a, b - stride) + H(a, b + stride)) * .25f - h;
                        float flat = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.975f, .999f, n.y));
                        float basin = Mathf.Clamp01(.38f + depression * 5f);
                        float hold = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.25f, .85f, n.y));
                        vertices.Add(transform.InverseTransformPoint(origin + new Vector3(a * dx, h + .035f, b * dz)));
                        weatherNormals.Add(transform.InverseTransformDirection(terrain.transform.TransformDirection(n)).normalized);
                        colors.Add(new Color(flat * basin, hold, 0, 1));
                    }
                for (int j = 0; j < nz - 1; j++)
                    for (int i = 0; i < nx - 1; i++)
                    {
                        int a = first + j * nx + i;
                        triangles.Add(a); triangles.Add(a + nx); triangles.Add(a + 1);
                        triangles.Add(a + 1); triangles.Add(a + nx); triangles.Add(a + nx + 1);
                    }
            }
            weatherMesh.Clear();
            weatherMesh.SetVertices(vertices); weatherMesh.SetNormals(weatherNormals);
            weatherMesh.SetColors(colors); weatherMesh.SetTriangles(triangles, 0); weatherMesh.RecalculateBounds();
        }

        struct Sample
        {
            public Terrain terrain;
            public float ground, paving, soil, sand, grass, ash;
        }

        bool ReadSurface(float x, float z, out Sample s)
        {
            foreach (Terrain terrain in terrains)
            {
                if (terrain == null) continue;
                Vector3 origin = terrain.transform.position, size = terrain.terrainData.size;
                float u = (x - origin.x) / size.x, v = (z - origin.z) / size.z;
                if (u < 0 || v < 0 || u >= 1 || v >= 1) continue;
                TerrainData data = terrain.terrainData;
                float y = terrain.SampleHeight(new Vector3(x, 0, z)) + origin.y;
                if (y <= 18.4f || data.GetSteepness(u, v) > 26f) break;
                int ax = Mathf.Clamp(Mathf.FloorToInt(u * data.alphamapWidth), 0, data.alphamapWidth - 1);
                int az = Mathf.Clamp(Mathf.FloorToInt(v * data.alphamapHeight), 0, data.alphamapHeight - 1);
                float[,,] weights = data.GetAlphamaps(ax, az, 1, 1);
                s = new Sample { terrain = terrain, ground = y };
                TerrainLayer[] layers = data.terrainLayers;
                for (int i = 0; i < layers.Length; i++)
                {
                    if (layers[i] == null) continue;
                    float weight = weights[0,0,i];
                    switch (layers[i].name)
                    {
                        case "paving": s.paving += weight; break;
                        case "soil": case "dirt": s.soil += weight; break;
                        case "sand": s.sand += weight; break;
                        case "grass": case "forest_grass": s.grass += weight; break;
                        case "ash": s.ash += weight; break;
                    }
                }
                return true;
            }
            s = default;
            return false;
        }

        void RebuildNearGround()
        {
            vertices.Clear(); uv.Clear(); colors.Clear(); triangles.Clear();
            if (leaves != null) leaves.Clear();
            if (stones != null) stones.Clear();

            for (int z = cellZ-Radius; z <= cellZ+Radius; z++)
                for (int x = cellX-Radius; x <= cellX+Radius; x++)
                {
                    var rng = new System.Random(unchecked((int)WorldWearPolicy.CellSeed(x,z,19)));
                    float rand() => (float)rng.NextDouble();
                    float px = (x+.2f+.6f*rand())*Cell, pz=(z+.2f+.6f*rand())*Cell;
                    if (!ReadSurface(px,pz,out Sample ground)) continue;
                    float moisture = WorldWearPolicy.Moisture(px,pz);
                    // Visible wear on paving and tracks; no extra terrain layers or physics.
                    if (ground.paving + ground.soil > .32f && groundMesh != null)
                    {
                        bool moss = rand() < moisture * (ground.paving > .35f ? .68f : .26f);
                        Color c = moss ? new Color(.115f,.165f,.067f,.85f) : new Color(.24f,.16f,.085f,.72f);
                        if (ground.ash > .2f) c = new Color(.085f,.071f,.06f,.68f);
                        AddPatch(ground.terrain, px,pz,1.0f+rand()*1.7f,c);
                        if (ground.paving > .45f && rand() > .35f)
                            AddPatch(ground.terrain, px+.8f,pz-.7f,.45f+rand()*.55f,new Color(.10f,.14f,.045f,.72f));
                    }
                    // Independent deterministic random stream; reducing detail removes only the last entries.
                    rng = new System.Random(unchecked((int)WorldWearPolicy.CellSeed(x,z,41)));
                    int count = WorldWearPolicy.LitterPerCell(tier);
                    for (int i=0; i<count; i++)
                    {
                        float lx=(x+rand())*Cell, lz=(z+rand())*Cell;
                        // Sample the terrain position directly; reuse the cell's surface classification.
                        Sample surface = ground;
                        Vector3 origin = surface.terrain.transform.position, dimensions = surface.terrain.terrainData.size;
                        if (lx < origin.x || lz < origin.z || lx >= origin.x+dimensions.x || lz >= origin.z+dimensions.z) continue;
                        surface.ground = surface.terrain.SampleHeight(new Vector3(lx,0,lz)) + origin.y;
                        if (surface.ground <= 18.4f) continue;
                        bool leaf = rand() < moisture*(.4f+.6f*surface.grass) && surface.sand < .5f && surface.ash < .4f;
                        float angle=rand()*360, scale=leaf?.10f+rand()*.15f:.045f+rand()*.12f;
                        var tint=leaf?Color.Lerp(new Color(.36f,.23f,.07f),new Color(.48f,.49f,.15f),rand()):
                            Color.Lerp(new Color(.25f,.22f,.19f),new Color(.59f,.52f,.42f),rand());
                        // No litter inside solids: a short ray only accepts terrain as the first hit.
                        var position=new Vector3(lx,surface.ground+.04f,lz);
                        if (Physics.Raycast(position+Vector3.up*2f,Vector3.down,out RaycastHit hit,2.3f,~0,QueryTriggerInteraction.Ignore)
                            && hit.collider is not TerrainCollider) continue;
                        EmitSettled(leaf?leaves:stones,position,scale,tint,angle);
                    }
                }
            if (groundMesh != null)
            {
                groundMesh.Clear();
                groundMesh.SetVertices(vertices); groundMesh.SetUVs(0,uv); groundMesh.SetColors(colors);
                groundMesh.SetTriangles(triangles,0); groundMesh.RecalculateNormals(); groundMesh.RecalculateBounds();
            }
            RebuildVines();
        }

        // Individual leaf cards grow outward from actual masonry surfaces, rather than from a bounding box.
        void RebuildVines()
        {
            if(vineMesh==null) return;
            vertices.Clear(); uv.Clear(); colors.Clear(); triangles.Clear();
            Vector3 centre=new Vector3((cellX+.5f)*Cell,0,(cellZ+.5f)*Cell);
            int facades=0;
            foreach(var collider in structures)
            {
                if(collider==null || !collider.enabled || facades>=16) continue;
                Bounds b=collider.bounds;
                Vector2 distance=new Vector2(b.center.x-centre.x,b.center.z-centre.z);
                if(distance.sqrMagnitude>42*42 || b.size.y<2 || Mathf.Min(b.size.x,b.size.z)<1.2f) continue;
                var renderer=collider.GetComponent<MeshRenderer>();
                if(renderer==null) continue;
                float suitability=0;
                foreach(var mat in renderer.sharedMaterials)
                    if(mat!=null && WorldWearPolicy.EligibleMaterial(mat.name))
                        suitability=Mathf.Max(suitability,WorldWearPolicy.MaterialWear(mat.name).z);
                if(suitability<=.15f) continue;
                int x=Mathf.RoundToInt(b.center.x*10),z=Mathf.RoundToInt(b.center.z*10);
                var rng=new System.Random(unchecked((int)WorldWearPolicy.CellSeed(x,z,78)));
                float r()=>(float)rng.NextDouble();
                float moisture=WorldWearPolicy.Moisture(b.center.x,b.center.z);
                if(r() > suitability*moisture*1.75f) continue;
                int face=rng.Next(4);
                Vector3 normal=face==0?Vector3.forward:face==1?Vector3.back:face==2?Vector3.right:Vector3.left;
                Vector3 tangent=Vector3.Cross(Vector3.up,normal);
                float reach=Mathf.Abs(normal.x)*b.extents.x+Mathf.Abs(normal.z)*b.extents.z+1f;
                float span=Mathf.Max(.1f,Mathf.Abs(tangent.x)*b.extents.x+Mathf.Abs(tangent.z)*b.extents.z);
                float lateral=(r()-.5f)*span*1.1f, height=.6f+r()*2f;
                Vector3 basePoint=new Vector3(b.center.x,collider.transform.position.y,b.center.z);
                int before=vertices.Count;
                for(int j=0;j<18;j++)
                {
                    float y=.20f+height*j/17f;
                    Vector3 start=basePoint+Vector3.up*y+tangent*(lateral+Mathf.Sin(j*.6f)*.15f+(r()-.5f)*.32f)+normal*reach;
                    if(!collider.Raycast(new Ray(start,-normal),out RaycastHit hit,reach*1.9f) || Mathf.Abs(hit.normal.y)>.35f) continue;
                    Vector3 n=hit.normal.normalized, t=Vector3.Cross(Vector3.up,n).normalized;
                    if(t.sqrMagnitude<.1f)continue;
                    float size=.09f+r()*.085f;
                    float side=j%2==0?-1:1;
                    Vector3 p=hit.point+n*(.045f+r()*.04f)+t*side*.07f;
                    Color tint=Color.Lerp(new Color(.13f,.23f,.06f),new Color(.30f,.42f,.11f),r());
                    // The top is raised above the wall, exposing silhouettes at grazing angles.
                    int k=vertices.Count;
                    vertices.Add(transform.InverseTransformPoint(p-t*size-Vector3.up*size));
                    vertices.Add(transform.InverseTransformPoint(p-t*size*.72f+Vector3.up*size+n*size*.65f));
                    vertices.Add(transform.InverseTransformPoint(p+t*size*.72f+Vector3.up*size+n*size*.65f));
                    vertices.Add(transform.InverseTransformPoint(p+t*size-Vector3.up*size));
                    uv.Add(Vector2.zero);uv.Add(Vector2.up);uv.Add(Vector2.one);uv.Add(Vector2.right);
                    for(int v=0;v<4;v++)colors.Add(tint);
                    triangles.Add(k);triangles.Add(k+1);triangles.Add(k+2);
                    triangles.Add(k);triangles.Add(k+2);triangles.Add(k+3);
                }
                if(vertices.Count>before)facades++;
            }
            vineMesh.Clear();vineMesh.SetVertices(vertices);vineMesh.SetUVs(0,uv);vineMesh.SetColors(colors);
            vineMesh.SetTriangles(triangles,0);vineMesh.RecalculateNormals();vineMesh.RecalculateBounds();
        }

        void AddPatch(Terrain terrain,float x,float z,float radius,Color tint)
        {
            const int Segments=4;
            Vector3 origin=terrain.transform.position, size=terrain.terrainData.size;
            if(x-radius<origin.x||z-radius<origin.z||x+radius>=origin.x+size.x||z+radius>=origin.z+size.z) return;
            int start=vertices.Count;
            for(int j=0;j<=Segments;j++)
                for(int i=0;i<=Segments;i++)
                {
                    float u=i/(float)Segments,v=j/(float)Segments;
                    Vector3 p=new Vector3(x+(u*2-1)*radius,0,z+(v*2-1)*radius);
                    p.y=terrain.SampleHeight(p)+origin.y+.065f;
                    vertices.Add(transform.InverseTransformPoint(p)); uv.Add(new Vector2(u,v)); colors.Add(tint);
                }
            int stride=Segments+1;
            for(int j=0;j<Segments;j++)
                for(int i=0;i<Segments;i++)
                {
                    int a=start+j*stride+i,b=a+stride;
                    triangles.Add(a); triangles.Add(b); triangles.Add(a+1);
                    triangles.Add(a+1); triangles.Add(b); triangles.Add(b+1);
                }
        }

        static void EmitSettled(ParticleSystem ps,Vector3 position,float size,Color color,float yaw)
        {
            if(ps==null) return;
            var emit=new ParticleSystem.EmitParams { position=position, velocity=Vector3.zero,
                startSize=size,startColor=color,startLifetime=100000f,
                rotation3D=new Vector3(0,yaw,0),randomSeed=(uint)Mathf.Max(1,Mathf.RoundToInt(yaw*100f)) };
            ps.Emit(emit,1);
        }

        void EmitAir(Vector3 centre,WeatherState weather,float dt)
        {
            if (weather.Precipitation != Precipitation.None)
            {
                if (flyingLeaves != null) flyingLeaves.Clear();
                if (sand != null) sand.Clear();
                if (dust != null) dust.Clear();
                sandDebt = dustDebt = leafDebt = 0;
                return;
            }
            if(!ReadSurface(centre.x,centre.z,out Sample ground)) return;
            float amount=WorldWearPolicy.AirborneAmount(weather,wetness);
            float angle=weather.WindDirection*Mathf.Deg2Rad;
            Vector3 wind=new Vector3(Mathf.Sin(angle),0,Mathf.Cos(angle))*Mathf.Clamp(weather.WindSpeed,.5f,12);
            float dry=ground.sand+ground.soil+ground.ash+ground.paving*.35f;
            float vegetation=WorldWearPolicy.Moisture(centre.x,centre.z)*(ground.grass+.35f);
            EmitRate(flyingLeaves,ref leafDebt,WorldWearPolicy.LeafBudget(tier)*.17f*amount*vegetation,dt,centre,wind,0);
            EmitRate(sand,ref sandDebt,WorldWearPolicy.SandBudget(tier)*.22f*amount*dry,dt,centre,wind,1);
            EmitRate(dust,ref dustDebt,WorldWearPolicy.DustBudget(tier)*.12f*amount*dry,dt,centre,wind,2);
        }

        void EmitRate(ParticleSystem ps,ref float debt,float rate,float dt,Vector3 centre,Vector3 wind,int type)
        {
            if(ps==null||rate<=0) { debt=0; return; }
            debt+=rate*dt;
            int n=Mathf.Min(8,(int)debt); debt-=n;
            for(int i=0;i<n;i++)
            {
                // Emit upwind of the viewer, with a deterministic presentation-only random stream.
                float radius = Mathf.Sqrt(AirRandom()) * 13f;
                float theta = AirRandom() * Mathf.PI * 2;
                Vector2 offset = new Vector2(Mathf.Cos(theta), Mathf.Sin(theta)) * radius;
                offset -= new Vector2(wind.x, wind.z).normalized * 3f;
                float x=centre.x+offset.x,z=centre.z+offset.y;
                if(!ReadSurface(x,z,out Sample s)) continue;
                if(type!=0 && s.sand+s.soil+s.ash+s.paving*.35f<.25f) continue;
                if(type==0 && s.sand+s.ash>.7f) continue;
                float y=s.ground+(type==2?AirRange(.25f,1.6f):AirRange(.1f,.35f));
                var v=wind*(type==0?.6f:type==1?.45f:.28f)+Vector3.up*(type==0?.55f:.10f);
                if(Physics.Raycast(new Vector3(x,y+1.5f,z), Vector3.down, out var hit, 1.8f, ~0, QueryTriggerInteraction.Ignore) && hit.collider is not TerrainCollider) continue;
                float size=type==0?AirRange(.12f,.24f):type==1?AirRange(.035f,.095f):AirRange(.65f,1.8f);
                Color tint=type==0?new Color(.43f,.31f,.10f,.9f):type==1?new Color(.66f,.52f,.32f,.37f):new Color(.59f,.51f,.41f,.14f);
                if(s.ash>.4f && type!=0) tint=new Color(.29f,.25f,.23f,tint.a);
                ps.Emit(new ParticleSystem.EmitParams { position=new Vector3(x,y,z),velocity=v,startSize=size,
                    startLifetime=type==0?3.5f:type==1?2f:4f,startColor=tint,
                    rotation3D=new Vector3(AirRange(0,360),AirRange(0,360),AirRange(0,360)) },1);
            }
        }

        ParticleSystem CreateParticles(string name,Material material,Mesh mesh,int max,bool stationary)
        {
            var obj=new GameObject(name);
            obj.transform.SetParent(transform,false);
            var ps=obj.AddComponent<ParticleSystem>();
            ps.Stop(false,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=ps.main;
            main.playOnAwake=false; main.loop=true; main.maxParticles=max;
            main.simulationSpace=ParticleSystemSimulationSpace.World;
            main.startSpeed=0; main.gravityModifier=0;
            main.startRotation3D=true;
            main.cullingMode=ParticleSystemCullingMode.AlwaysSimulate;
            var emission=ps.emission; emission.enabled=false;
            var shape=ps.shape; shape.enabled=false;
            var renderer=ps.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial=material;
            renderer.shadowCastingMode=ShadowCastingMode.Off; renderer.receiveShadows=false;
            if(mesh!=null) { renderer.renderMode=ParticleSystemRenderMode.Mesh; renderer.mesh=mesh; }
            else renderer.renderMode=ParticleSystemRenderMode.Billboard;
            if(!stationary)
            {
                var lifetime=ps.colorOverLifetime; lifetime.enabled=true;
                var gradient=new Gradient();
                gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
                    new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(1,.15f),new GradientAlphaKey(.8f,.55f),new GradientAlphaKey(0,1)});
                lifetime.color=gradient;
                if(mesh!=null)
                {
                    var spin=ps.rotationOverLifetime; spin.enabled=true; spin.separateAxes=true;
                    spin.x=new ParticleSystem.MinMaxCurve(-1.5f,1.5f);
                    spin.y=new ParticleSystem.MinMaxCurve(-2f,2f);
                    spin.z=new ParticleSystem.MinMaxCurve(-1f,1f);
                }
            }
            ps.Play();
            return ps;
        }

        Material ParticleMaterial(Shader shader,string kind)
        {
            var material=Own(new Material(shader) {name=kind});
            const int size=64;
            var texture=Own(new Texture2D(size,size,TextureFormat.RGBA32,true) {name=kind+" sprite",wrapMode=TextureWrapMode.Clamp});
            var pixels=new Color[size*size];
            for(int y=0;y<size;y++)
                for(int x=0;x<size;x++)
                {
                    float u=(x+.5f)/size*2-1,v=(y+.5f)/size*2-1;
                    float noise=Mathf.PerlinNoise(x*.24f,y*.24f);
                    float a,shade;
                    if(kind=="Leaf")
                    {
                        float width=Mathf.Sin(Mathf.Clamp01((v+1)*.5f)*Mathf.PI)*.72f;
                        a=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(width-.055f,width+.025f,Mathf.Abs(u+.13f*v*v)));
                        shade=.6f+.35f*noise+.13f*(1-Mathf.SmoothStep(0,1,Mathf.Abs(u)*16));
                    }
                    else if(kind=="Stone") { a=1; shade=.60f+.4f*noise; }
                    else { a=Mathf.Pow(Mathf.Clamp01(1-Mathf.Sqrt(u*u+v*v)+(noise-.5f)*.22f),1.8f); shade=.82f+noise*.18f; }
                    pixels[y*size+x]=new Color(shade,shade,shade,a);
                }
            texture.SetPixels(pixels);texture.Apply(true,true);material.mainTexture=texture;
            return material;
        }

        static Mesh MakeLeafMesh()
        {
            var mesh=new Mesh { name="Leaf card" };
            mesh.vertices=new[]{new Vector3(-.5f,0,-.5f),new Vector3(-.38f,.10f,.5f),new Vector3(.38f,.10f,.5f),new Vector3(.5f,0,-.5f)};
            mesh.uv=new[]{Vector2.zero,Vector2.up,Vector2.one,Vector2.right};
            mesh.triangles=new[]{0,1,2,0,2,3};mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
        }

        static Mesh MakeStoneMesh()
        {
            var mesh=new Mesh {name="Pebble"};
            mesh.vertices=new[]{new Vector3(-.5f,0,0),new Vector3(0,0,.43f),new Vector3(.46f,0,.06f),new Vector3(.06f,0,-.38f),
                new Vector3(-.10f,.37f,.03f),new Vector3(0,-.12f,0)};
            mesh.uv=new[]{new Vector2(0,.5f),new Vector2(.5f,1),new Vector2(1,.5f),new Vector2(.5f,0),new Vector2(.5f,.5f),new Vector2(.45f,.45f)};
            mesh.triangles=new[]{0,4,1,1,4,2,2,4,3,3,4,0,0,1,5,1,2,5,2,3,5,3,0,5};
            mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
        }

        void OnEnable()
        {
            publishedWetness=publishedRainWetness=publishedRainPuddles=publishedSnow=publishedPuddles=float.NaN;
            ConfigureFireTier();
        }

        void OnDisable()
        {
            if (weatherRenderer != null) weatherRenderer.enabled = false;
            Shader.SetGlobalFloat(WetnessId, 0);
            Shader.SetGlobalFloat(RainWetnessId, 0);
            Shader.SetGlobalFloat(RainPuddlesId, 0);
            Shader.SetGlobalFloat(SnowId, 0);
            Shader.SetGlobalFloat(PuddleId, 0);
            RestoreFireSurfaces();
            if (fireFlames != null) fireFlames.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (fireTongues != null) fireTongues.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (fireSparks != null) fireSparks.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (fireSmoke != null) fireSmoke.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        void OnDestroy()
        {
            RestoreFireSurfaces();
            foreach(var pair in originals) if(pair.Key!=null) pair.Key.sharedMaterials=pair.Value;
            foreach(var asset in owned) if(asset!=null) Destroy(asset);
            Shader.SetGlobalFloat(WetnessId,0);
            Shader.SetGlobalFloat(RainWetnessId,0);
            Shader.SetGlobalFloat(RainPuddlesId,0);
            Shader.SetGlobalFloat(SnowId,0);
            Shader.SetGlobalFloat(PuddleId,0);
        }
    }
}
