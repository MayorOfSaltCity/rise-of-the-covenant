using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Covenant.WorldBuilding;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Random = System.Random;

/// <summary>Builds terrain, rivers and the civilisations' settlements into the GameWorld scene.</summary>
public static class CovenantWorldAssembly
{
    const string Root = "Assets/World/Generated";
    const string ScenePath = "Assets/Scenes/GameWorld.unity";
    const string WorldName = "Trivium World";
    const int GridW = 1537, GridH = 1025, TileRes = 257, TilesX = 6, TilesZ = 4, AlphaRes = 256;
    const float Cell = 2, TileSize = 512, MaxHeight = 180, Sea = 18;

    static float[,] height;
    static Terrain[] finishedTerrain;
    static CovenantContourLayout contours;
    static readonly List<(Vector2 a, Vector2 b, bool stairs)> footways = new List<(Vector2, Vector2, bool)>();
    static readonly List<(Transform building, string key, Bounds bounds)> blockers = new List<(Transform,string,Bounds)>();
    static readonly List<(Transform building, string key, Bounds bounds)> entrances = new List<(Transform, string, Bounds)>();
    static CovenantContourLayout.Geometry support, steps;
    static int failedRoutes, failedBuildings;
    static bool refitting;
    static readonly List<(Vector2 p,Vector2 dir)> crossingAnchors = new List<(Vector2,Vector2)>();
    static void ResetLayout()
    {
        finishedTerrain=null;
        random = new Random(1107);
        roads.Clear(); occupied.Clear(); river.Clear(); patches.Clear(); footways.Clear(); entrances.Clear(); blockers.Clear(); crossingAnchors.Clear();
        support = new CovenantContourLayout.Geometry(); steps = new CovenantContourLayout.Geometry();
        failedRoutes = failedBuildings = 0; indexedRiverCount=-1; indexedBlockerCount=-1;
        contours = new CovenantContourLayout(Ground, Dry);
    }
    static bool Dry(Vector2 p) => p.x >= 2 && p.y >= 2 && p.x < TilesX*TileSize-2 && p.y < TilesZ*TileSize-2 &&
        Ground(p) > Sea + .75f && RiverDistance(p) > 1.2f;
    static Random random;
    static Transform world, group;
    static readonly List<(Vector2 a, Vector2 b, float half, string paint)> roads = new List<(Vector2, Vector2, float, string)>();
    static readonly List<(Vector2 centre, float radius)> occupied = new List<(Vector2, float)>();
    static readonly List<(Vector2 p, float level, float half)> river = new List<(Vector2, float, float)>();
    static readonly List<(Vector2 centre, Vector2 half, string paint)> patches = new List<(Vector2, Vector2, string)>();

    static Vector2 P(float x, float z) => new Vector2(x, z);

    [MenuItem("Covenant/World/Assemble World")]
    public static void Assemble()
    {
        CovenantPrefabLibraryAudit.RequireIdle();
        CovenantTerrainWeatherBinding.RequireShaders();
        refitting = false;
        worksFolder=null;
        ResetLayout();
        LoadHeights();

        var existingScene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
        if(existingScene.GetRootGameObjects().Any(g=>g.name==WorldName))
            throw new InvalidOperationException("GameWorld already contains an authored world. Run Covenant > World > Refit Settlements to Landscape instead.");
        // Retain materials, packed maps, roof choices and asset GUIDs across assembly.
        Directory.CreateDirectory(Root + "/Terrain");
        AssetDatabase.Refresh();
        WorldTextures.Build(Root);
        WorldArchitecture.Build(Root);

        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        foreach (var obj in scene.GetRootGameObjects())
            if (obj.name == "Temporary test ground" || obj.name == WorldName) UnityEngine.Object.DestroyImmediate(obj);
        world = new GameObject(WorldName).transform;

        CarveRiver(9, P(880, 1570), P(950, 1440), P(1010, 1270), P(940, 1060), P(1030, 870), P(965, 650), P(1060, 450), P(1005, 270), P(1010, 40));
        CarveRiver(5, P(1390, 1370), P(1260, 1180), P(1150, 990), P(1030, 870));
        var sites = Settlements();
        var terrains = BuildTerrain();
        BuildWater();
        foreach (var site in sites) site();
        var towns=world.Cast<Transform>().Where(t=>t.name.StartsWith("C0",StringComparison.Ordinal)&&!t.name.StartsWith("C06",StringComparison.Ordinal))
            .SelectMany(t=>t.Cast<Transform>()).ToArray();
        AddPublicHouses(towns,blockers.Concat(entrances).Select(b=>(b.building,b.key,b.bounds)));
        // Plan roads on the regional surface, then build geometry against the final surface.
        var buildings = blockers.Concat(entrances).GroupBy(b => b.building).Select(g => g.First()).ToArray();
        var regionalRoads = roads.ToArray();
        var regionalFootways = footways.ToArray();
        int regionalFailures = failedRoutes;
        ConnectEntrances();
        CovenantSettlementTerrain.Apply(world,CovenantSettlementTerrain.RequestedSpacing,roads.Select(r=>new CovenantSettlementTerrain.Street(r.a,r.b,r.half,r.paint)),true);
        BindFinishedTerrain(terrains, buildings);
        roads.Clear(); roads.AddRange(regionalRoads);
        footways.Clear(); footways.AddRange(regionalFootways);
        failedRoutes = regionalFailures;
        ConnectEntrances();
        Bridges();
        BuildContourWorks();
        Paint(terrains);
        CovenantSettlementDressing.GenerateForests(scene);
        CovenantLandscapeRelief.Apply(terrains.Cast<Terrain>().ToArray(),roads.Select(r=>new CovenantSettlementTerrain.Street(r.a,r.b,r.half,r.paint)));
        CovenantTerrainWeatherBinding.Refresh(terrains.Cast<Terrain>().ToList());
        Atmosphere(scene);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        SaveRegionalNetwork(regionalRoads,regionalFootways);
        AssetDatabase.SaveAssets();
        Debug.Log("World assembled: " + world.GetComponentsInChildren<MeshFilter>().Length + " structures; " +
            failedRoutes + " unresolved routes, " + failedBuildings + " unsuitable landmark plots.");
    }

    // ---- Terrain ----

    static void LoadHeights()
    {
        var source = CovenantTerrainSource.Read();
        height = new float[GridW, GridH];
        for (int z = 0; z < GridH; z++)
            for (int x = 0; x < GridW; x++)
                height[x, z] = source[z, x] * MaxHeight;
    }

    static float Ground(float x, float z)
    {
        if(finishedTerrain!=null)foreach(var tile in finishedTerrain)
        {
            var o=tile.transform.position;var s=tile.terrainData.size;
            if(x>=o.x&&z>=o.z&&x<=o.x+s.x&&z<=o.z+s.z)return tile.SampleHeight(new Vector3(x,0,z))+o.y;
        }
        float gx = Mathf.Clamp(x / Cell, 0, GridW - 1.001f), gz = Mathf.Clamp(z / Cell, 0, GridH - 1.001f);
        int i = (int)gx, j = (int)gz;
        return Mathf.Lerp(Mathf.Lerp(height[i, j], height[i + 1, j], gx - i), Mathf.Lerp(height[i, j + 1], height[i + 1, j + 1], gx - i), gz - j);
    }

    static float Ground(Vector2 p) => Ground(p.x, p.y);

    static void Each(Vector2 centre, float radius, Action<int, int, float> action)
    {
        int x0 = Mathf.Max(0, (int)((centre.x - radius) / Cell)), x1 = Mathf.Min(GridW - 1, (int)((centre.x + radius) / Cell) + 1);
        int z0 = Mathf.Max(0, (int)((centre.y - radius) / Cell)), z1 = Mathf.Min(GridH - 1, (int)((centre.y + radius) / Cell) + 1);
        for (int j = z0; j <= z1; j++)
            for (int i = x0; i <= x1; i++)
            {
                float d = Vector2.Distance(centre, P(i * Cell, j * Cell));
                if (d <= radius) action(i, j, d);
            }
    }

    static void CarveRiver(float half, params Vector2[] path)
    {
        var samples = new List<(Vector2 p, float level, float half)>();
        for (int s = 0; s + 1 < path.Length; s++)
        {
            int steps = Mathf.CeilToInt(Vector2.Distance(path[s], path[s + 1]) / 4);
            for (int i = 0; i < steps; i++)
            {
                float t = i / (float)steps;
                var p = Vector2.Lerp(path[s], path[s + 1], t);
                var side = Vector2.Perpendicular(path[s + 1] - path[s]).normalized;
                p += side * (Mathf.Sin((s + t) * Mathf.PI * 2) * 14);
                samples.Add((p, 0, half * (1 + .5f * (s + t) / path.Length)));
            }
        }
        // Water only ever flows downhill towards the sea.
        float level = float.MaxValue;
        for (int i = 0; i < samples.Count; i++)
        {
            level = Mathf.Max(Sea, Mathf.Min(level, Ground(samples[i].p) - 1.5f));
            samples[i] = (samples[i].p, level, samples[i].half);
        }
        // A tributary must not sit below the river it joins.
        if (river.Count > 0)
        {
            var join = river.OrderBy(r => Vector2.SqrMagnitude(r.p - path[path.Length - 1])).First().level;
            samples = samples.Select(s => (s.p, Mathf.Max(s.level, join), s.half)).ToList();
        }
        foreach (var s in samples)
            Each(s.p, s.half + 60, (i, j, d) =>
            {
                if (height[i, j] < Sea - 1) return;
                float bank = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(s.half, s.half + 60, d));
                float target = Mathf.Lerp(s.level - 2.5f, Mathf.Max(height[i, j], s.level + 1), bank);
                if (d < s.half + 14 || target < height[i, j]) height[i, j] = Mathf.Min(height[i, j], target);
            });
        river.AddRange(samples);
    }

    static readonly Dictionary<(int,int),List<(Vector2 p,float level,float half)>> riverBins = new Dictionary<(int,int),List<(Vector2,float,float)>>();
    static int indexedRiverCount=-1;
    static float RiverDistance(Vector2 p)
    {
        if(indexedRiverCount!=river.Count)
        {
            riverBins.Clear();indexedRiverCount=river.Count;
            foreach(var r in river)
            {
                var key=(Mathf.FloorToInt(r.p.x/64),Mathf.FloorToInt(r.p.y/64));
                if(!riverBins.TryGetValue(key,out var list))riverBins[key]=list=new List<(Vector2,float,float)>();
                list.Add(r);
            }
        }
        float best=float.MaxValue;int ix=Mathf.FloorToInt(p.x/64),iz=Mathf.FloorToInt(p.y/64);
        for(int z=iz-2;z<=iz+2;z++)for(int x=ix-2;x<=ix+2;x++)
            if(riverBins.TryGetValue((x,z),out var list))foreach(var r in list)
                best=Mathf.Min(best,Vector2.Distance(r.p,p)-r.half);
        return best;
    }

    // Select a settlement anchor, not a machine-graded circular platform.
    static Vector2 Site(Vector2 wanted, float radius, float search = 50)
    {
        var best = wanted; float score = float.PositiveInfinity;
        for (float dz = -search; dz <= search; dz += 10)
        for (float dx = -search; dx <= search; dx += 10)
        {
            var c = wanted + P(dx,dz);
            if (!Dry(c)) continue;
            float value = P(dx,dz).magnitude*.10f;
            for (int a=0;a<16;a++)
            {
                var q=c+P(Mathf.Cos(a*Mathf.PI/8),Mathf.Sin(a*Mathf.PI/8))*radius*.7f;
                if(!Dry(q))value+=7;
                else value+=Mathf.Abs(Ground(q)-Ground(c))*.08f;
            }
            if(value<score){score=value;best=c;}
        }
        return best;
    }

    static Vector2 Coast(float x, float z, int direction)
    {
        for(int i=0;i<240&&Ground(x,z)<=Sea+1&&x>4&&x<3070;i++)x-=direction*2;
        for(int i=0;i<600&&Ground(x,z)>Sea+1&&x>4&&x<3070;i++)x+=direction*2;
        return P(x,z);
    }

    static Terrain[,] BuildTerrain()
    {
        var terrains = new Terrain[TilesX, TilesZ];
        var layers = CovenantLandscapeRelief.BaseLayers.Concat(new[]{CovenantLandscapeRelief.ForestLayer}).Select(WorldTextures.Layer).ToArray();
        var parent = new GameObject("Terrain").transform;
        parent.SetParent(world);
        for (int tz = 0; tz < TilesZ; tz++)
            for (int tx = 0; tx < TilesX; tx++)
            {
                var data = new TerrainData { heightmapResolution = TileRes, alphamapResolution = AlphaRes, baseMapResolution = 256 };
                data.size = new Vector3(TileSize, MaxHeight, TileSize);
                var heights = new float[TileRes, TileRes];
                for (int j = 0; j < TileRes; j++)
                    for (int i = 0; i < TileRes; i++)
                        heights[j, i] = height[tx * 256 + i, tz * 256 + j] / MaxHeight;
                data.SetHeights(0, 0, heights);
                string path = $"{Root}/Terrain/tile_{tx}_{tz}.asset";
                var retained = AssetDatabase.LoadAssetAtPath<TerrainData>(path);
                if (retained != null)
                {
                    EditorUtility.CopySerialized(data, retained);
                    UnityEngine.Object.DestroyImmediate(data); data = retained;
                    EditorUtility.SetDirty(data);
                }
                else AssetDatabase.CreateAsset(data, path);
                data.terrainLayers = layers;
                var obj = Terrain.CreateTerrainGameObject(data);
                obj.name = $"Terrain_{tx}_{tz}";
                obj.transform.SetParent(parent);
                obj.transform.position = new Vector3(tx * TileSize, 0, tz * TileSize);
                terrains[tx, tz] = obj.GetComponent<Terrain>();
                terrains[tx, tz].allowAutoConnect = false;
                terrains[tx, tz].heightmapPixelError = 6;
                terrains[tx, tz].basemapDistance = 900;
                terrains[tx, tz].materialTemplate = CovenantTerrainWeatherBinding.ExistingMaterial(data) ?? TerrainMaterial();
                // Rendering only: Built-in Standard uses layer normal maps with instancing.
                terrains[tx, tz].drawInstanced = true;
            }
        CovenantSettlementTerrain.DisconnectNeighbors(terrains.Cast<Terrain>().ToArray());
        return terrains;
    }

    static Material TerrainMaterial()
    {
        var path = Root + "/Materials/terrain.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        var shader = Resources.Load<Shader>("CovenantTerrainSurface");
        if (shader == null || !shader.isSupported)
            throw new InvalidOperationException("Covenant terrain surface shader unavailable.");
        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
        }
        else { material.shader = shader; EditorUtility.SetDirty(material); }
        return material;
    }

    static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
    {
        var ab = b - a;
        return Vector2.Distance(p, a + ab * Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(.001f, ab.sqrMagnitude)));
    }

    static void Paint(Terrain[,] terrains)
    {
        for (int tz = 0; tz < TilesZ; tz++)
            for (int tx = 0; tx < TilesX; tx++)
            {
                var data = terrains[tx, tz].terrainData;
                var names=data.terrainLayers.Select(l=>l.name).ToList();
                int alpha=data.heightmapResolution>257?1024:AlphaRes;
                data.alphamapResolution=alpha;
                var map = new float[alpha, alpha, names.Count];
                var bounds = new Rect(tx * TileSize - 20, tz * TileSize - 20, TileSize + 40, TileSize + 40);
                var nearRoads = roads.Where(r => Rect.MinMaxRect(Mathf.Min(r.a.x, r.b.x), Mathf.Min(r.a.y, r.b.y), Mathf.Max(r.a.x, r.b.x) + 1, Mathf.Max(r.a.y, r.b.y) + 1).Overlaps(bounds)).ToArray();
                var nearPatches = patches.Where(q => bounds.Overlaps(new Rect(q.centre - q.half, q.half * 2))).ToArray();
                var bins=new List<(Vector2 a,Vector2 b,float half,string paint)>[32,32];
                foreach(var r in nearRoads)
                {
                    float margin=r.half+4;
                    int x0=Mathf.Clamp(Mathf.FloorToInt((Mathf.Min(r.a.x,r.b.x)-margin-tx*TileSize)/16),0,31);
                    int x1=Mathf.Clamp(Mathf.FloorToInt((Mathf.Max(r.a.x,r.b.x)+margin-tx*TileSize)/16),0,31);
                    int z0=Mathf.Clamp(Mathf.FloorToInt((Mathf.Min(r.a.y,r.b.y)-margin-tz*TileSize)/16),0,31);
                    int z1=Mathf.Clamp(Mathf.FloorToInt((Mathf.Max(r.a.y,r.b.y)+margin-tz*TileSize)/16),0,31);
                    for(int bz=z0;bz<=z1;bz++)for(int bx=x0;bx<=x1;bx++)
                    {
                        if(bins[bx,bz]==null)bins[bx,bz]=new List<(Vector2,Vector2,float,string)>();
                        bins[bx,bz].Add(r);
                    }
                }
                for (int j = 0; j < alpha; j++)
                    for (int i = 0; i < alpha; i++)
                    {
                        float x = (tx + (i + .5f) / alpha) * TileSize, z = (tz + (j + .5f) / alpha) * TileSize;
                        var p = P(x, z);
                        float h = data.GetInterpolatedHeight((i + .5f) / alpha, (j + .5f) / alpha) + terrains[tx, tz].transform.position.y;
                        float slope = data.GetSteepness((i + .5f) / alpha, (j + .5f) / alpha);
                        float noise = Mathf.PerlinNoise(x * .03f, z * .03f) - .5f;
                        var weight = new float[names.Count];
                        float sand = 1 - Mathf.InverseLerp(Sea + 1.5f, Sea + 5, h + noise * 3);
                        float rock = Mathf.Max(Mathf.InverseLerp(19, 32, slope + noise * 10), Mathf.InverseLerp(95, 120, h + noise * 20));
                        float volcanic = Mathf.InverseLerp(1180, 1420, z + noise * 200) * (1 - Mathf.InverseLerp(1650, 1850, x));
                        weight[1] = sand;
                        weight[2] = rock * (1 - sand);
                        weight[3] = volcanic * (1 - sand) * (1 - rock);
                        weight[0] = Mathf.Max(0, 1 - weight[1] - weight[2] - weight[3]);
                        void Cover(int layer, float amount)
                        {
                            if (amount <= 0 || layer < 0) return;
                            for (int k = 0; k < weight.Length; k++) weight[k] *= 1 - amount;
                            weight[layer] += amount;
                        }
                        foreach (var q in nearPatches)
                        {
                            var d = p - q.centre;
                            float edge = Mathf.Min(q.half.x - Mathf.Abs(d.x), q.half.y - Mathf.Abs(d.y)) + noise * 8;
                            Cover(names.IndexOf(q.paint), Mathf.InverseLerp(0, 4, edge) * (q.paint == "paving" ? 1-Mathf.InverseLerp(8,17,slope) : 1));
                        }
                        var localRoads=bins[i*32/alpha,j*32/alpha];
                        if(localRoads!=null)foreach (var r in localRoads)
                            Cover(names.IndexOf(r.paint), 1 - Mathf.InverseLerp(r.half, r.half + .45f, SegmentDistance(p, r.a, r.b)));
                        for (int k = 0; k < weight.Length; k++) map[j, i, k] = weight[k];
                    }
                data.SetAlphamaps(0, 0, map);
                EditorUtility.SetDirty(data);
            }
    }

    // ---- Water ----

    static void MeshObject(string name, Vector3[] vertices, int[] triangles, string material)
    {
        var mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, vertices = vertices, triangles = triangles };
        mesh.uv = vertices.Select(v => new Vector2(v.x, v.z)).ToArray();
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        AssetDatabase.CreateAsset(mesh, $"{Root}/Terrain/{name}.asset");
        var obj = new GameObject(name);
        obj.transform.SetParent(world);
        obj.AddComponent<MeshFilter>().sharedMesh = mesh;
        obj.AddComponent<MeshRenderer>().sharedMaterial = WorldTextures.Mat(material);
    }

    static void BuildWater()
    {
        float w = TilesX * TileSize, d = TilesZ * TileSize, m = 1500;
        MeshObject("Sea", new[] { new Vector3(-m, Sea, -m), new Vector3(-m, Sea, d + m), new Vector3(w + m, Sea, d + m), new Vector3(w + m, Sea, -m) },
            new[] { 0, 1, 2, 0, 2, 3 }, "sea");
        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        bool Joined(int a, int b) => Vector2.Distance(river[a].p, river[b].p) <= 20;
        for (int i = 0; i < river.Count; i++)
        {
            var s = river[i];
            int previous = i > 0 && Joined(i - 1, i) ? i - 1 : i, next = i + 1 < river.Count && Joined(i, i + 1) ? i + 1 : i;
            var side = Vector2.Perpendicular(river[next].p - river[previous].p).normalized * (s.half + 3);
            // Neighbouring segments share these two vertices, so the transparent surface never overlaps itself.
            vertices.Add(new Vector3(s.p.x + side.x, s.level + .05f, s.p.y + side.y));
            vertices.Add(new Vector3(s.p.x - side.x, s.level + .05f, s.p.y - side.y));
            if (previous == i || (river[previous].level <= Sea && Ground(river[previous].p) < Sea - 3)) continue;
            int n = i * 2;
            triangles.AddRange(new[] { n - 2, n, n + 1, n - 2, n + 1, n - 1 });
        }
        MeshObject("River", vertices.ToArray(), triangles.ToArray(), "river");
    }

    static void Bridges()
    {
        group = new GameObject("River crossings").transform;
        group.SetParent(world);
        var placed = new List<Vector2>();
        foreach (var road in roads.Where(r => r.paint == "dirt"))
            for (int i = 1; i < river.Count; i++)
            {
                var a = river[i - 1].p; var b = river[i].p;
                var d = road.b - road.a; var e = b - a;
                float cross = d.x * e.y - d.y * e.x;
                if (Mathf.Abs(cross) < .001f || e.magnitude > 20) continue;
                var f = a - road.a;
                float t = (f.x * e.y - f.y * e.x) / cross, u = (f.x * d.y - f.y * d.x) / cross;
                if (t < 0 || t > 1 || u < 0 || u > 1) continue;
                var at = road.a + d * t;
                if (placed.Any(q => Vector2.Distance(q, at) < 40)) continue;
                placed.Add(at);
                var bridge = Spawn("Bridge", at, Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg, river[i].level + 1.3f);
                bridge.transform.localScale = new Vector3(1, 1, Mathf.Max(1, (river[i].half * 2 + 14) / 34));
            }
    }

    // ---- Placement ----

    static GameObject Spawn(string key, Vector2 at, float yaw, float y)
    {
        var obj = (GameObject)PrefabUtility.InstantiatePrefab(WorldArchitecture.Prefab(key), group);
        obj.transform.SetPositionAndRotation(new Vector3(at.x, y, at.y), Quaternion.Euler(0, yaw, 0));
        return obj;
    }

    static Bounds PrefabBounds(string key) => WorldArchitecture.Prefab(key).GetComponent<MeshFilter>().sharedMesh.bounds;
    static float SupportLimit(string key, Bounds bounds)
    {
        if (key == "Field") return 3.5f;
        if (key == "CityWall" || key == "Palisade") return 3.0f;
        // The monumental prefabs already have deep masonry bases; ordinary homes do not.
        return Mathf.Max(bounds.size.x,bounds.size.z)>25 ? 6.5f : 3.0f;
    }
    static bool HasFoundation(string key) =>
        key != "GateArch" && key != "Fort" && key != "CityWall" && key != "Palisade" &&
        key != "Field" && key != "Graves" && key != "Well" && key != "RiverHouse" &&
        !key.StartsWith("RiverHouse") && !key.StartsWith("Ruin") && !key.StartsWith("BurnedHouse") &&
        key != "ShipFrame" && key != "MarketStall";
    static bool WalkTo(string key) => key != "CityWall" && key != "Palisade" && key != "Field" &&
        key != "Ship" && key != "Pier" && key != "Bridge" && key != "RuinWall" && key != "RuinColumns";
    static void RegisterBuilding(GameObject obj,string key,Bounds bounds,bool retained=false)
    {
        var p=P(obj.transform.position.x,obj.transform.position.z);
        float yaw=obj.transform.eulerAngles.y;
        if(key!="GateArch"&&key!="Ship"&&key!="Pier"&&key!="WaterMill")blockers.Add((obj.transform,key,bounds));
        if(key!="Field"&&key!="Ship"&&key!="Pier"&&key!="WaterMill")
        {
            if(retained)CovenantStructureGeometry.Support(obj.transform,Ground,support,Dry,SupportLimit(key,bounds));
            else CovenantStructureGeometry.Support(obj.transform,Ground,support);
        }
        if(WalkTo(key))entrances.Add((obj.transform,key,bounds));
    }
    static GameObject Put(string key, Vector2 at, float yaw, float reserve, string label = null, float lift = 0)
    {
        var b=PrefabBounds(key);
        bool clear(Vector2 p,float angle)=>!occupied.Any(o=>Vector2.Distance(o.centre,p)<o.radius+reserve*.78f) &&
            (key=="GateArch"||!roads.Any(r=>SegmentDistance(p,r.a,r.b)<r.half+reserve*.65f));
        if(!contours.Plot(at,yaw,b,Mathf.Clamp(reserve*3.2f,24,110),SupportLimit(key,b),clear,out var position,out var rotation,out float floor))
        {
            failedBuildings++;
            throw new InvalidOperationException("No non-terraforming plot for canon landmark "+(label??key)+" near "+at+
                ". The old scene must not be overwritten; review the location or use smaller architectural modules.");
        }
        occupied.Add((position,reserve));
        var obj=Spawn(key,position,rotation,floor+lift);
        if(label!=null)obj.name=label;
        RegisterBuilding(obj,key,b);
        return obj;
    }

    static bool Try(string key, Vector2 at, float yaw, float radius, float roadGap = .6f)
    {
        var b=PrefabBounds(key);
        bool clear(Vector2 p,float angle)=>!occupied.Any(o=>Vector2.Distance(o.centre,p)<o.radius+radius) &&
            !roads.Any(r=>SegmentDistance(p,r.a,r.b)<r.half+radius*roadGap);
        if(!contours.Plot(at,yaw,b,5,SupportLimit(key,b),clear,out var position,out var rotation,out float floor))return false;
        occupied.Add((position,radius));
        var obj=Spawn(key,position,rotation,floor);
        if(key=="Field")blockers.Add((obj.transform,key,b)); // Keep the original field mesh until terrain refinement.
        else RegisterBuilding(obj,key,b);
        return true;
    }

    static Vector2 Turn(Vector2 centre, float yaw, float right, float forward)
    {
        float a = yaw * Mathf.Deg2Rad;
        return centre + P(Mathf.Cos(a), -Mathf.Sin(a)) * right + P(Mathf.Sin(a), Mathf.Cos(a)) * forward;
    }

    static Vector2 NearestDry(Vector2 p,Vector2 toward)
    {
        if(Dry(p))return p;
        for(float d=2;d<=24;d+=2)
        {
            var q=p+(toward-p).normalized*d;
            if(Dry(q))return q;
        }
        return p;
    }

    static List<Vector2> Route(Vector2 a,Vector2 b,float half,string paint,bool foot,Func<Vector2,bool> open=null)
    {
        a=NearestDry(a,b); b=NearestDry(b,a);
        if(refitting&&entrances.Count>0&&open==null)
        {
            open=p=>!OnBuilding(p,null);
            Vector2 OpenEnd(Vector2 p)
            {
                if(Dry(p)&&open(p))return p;
                for(float r=2;r<=35;r+=2)for(int i=0;i<16;i++)
                {
                    var q=p+P(Mathf.Cos(i*Mathf.PI/8),Mathf.Sin(i*Mathf.PI/8))*r;
                    if(Dry(q)&&open(q))return q;
                }
                return p;
            }
            a=OpenEnd(a);b=OpenEnd(b);
        }
        var path=contours.Route(a,b,foot,open);
        if(path==null&&!foot)
        {
            path=contours.Route(a,b,true,open);
            if(path!=null){foot=true;half=1.1f;Debug.LogWarning($"Cart route replaced by pedestrian route from {a} to {b}");}
        }
        if(path==null){failedRoutes++;Debug.LogWarning($"No legal {(foot?"footpath":"cart road")} from {a} to {b}");return null;}
        for(int i=1;i<path.Count;i++)
        {
            if(!foot){roads.Add((path[i-1],path[i],half,paint));continue;}
            footways.Add((path[i-1],path[i],true));
            int n=Mathf.Max(1,Mathf.CeilToInt(Vector2.Distance(path[i-1],path[i])/4f));
            for(int j=0;j<n;j++)
            {
                var p=Vector2.Lerp(path[i-1],path[i],j/(float)n);
                var q=Vector2.Lerp(path[i-1],path[i],(j+1)/(float)n);
                float grade=Mathf.Abs(Ground(p)-Ground(q))/Mathf.Max(.01f,Vector2.Distance(p,q));
                roads.Add((p,q,grade>CovenantContourLayout.StairGrade?Mathf.Min(half,1.1f):half,paint));
            }
        }
        return path;
    }

    static void Road(string paint, float half, params Vector2[] points)
    {
        bool foot=paint=="paving"||half<=1.4f;
        for(int s=0;s+1<points.Length;s++)
        {
            var a=points[s];var b=points[s+1];var d=b-a;
            if(!foot)
            {
                // Preserve only designated river crossings. Routes on either side still obey cart grades.
                var crossings=new List<(float t,Vector2 at)>();
                for(int i=1;i<river.Count;i++)
                {
                    var e=river[i].p-river[i-1].p;var f=river[i-1].p-a;
                    float cross=d.x*e.y-d.y*e.x;
                    if(Mathf.Abs(cross)<.001f||e.magnitude>20)continue;
                    float t=(f.x*e.y-f.y*e.x)/cross,u=(f.x*d.y-f.y*d.x)/cross;
                    if(t>0&&t<1&&u>=0&&u<=1&&!crossings.Any(c=>Vector2.Distance(c.at,a+d*t)<40))crossings.Add((t,a+d*t));
                }
                var cursor=a;
                foreach(var cross in crossings.OrderBy(c=>c.t))
                {
                    var mid=cross.at;var dir=d.normalized;
                    if(refitting&&crossingAnchors.Count>0)
                    {
                        var existing=crossingAnchors.OrderBy(p=>Vector2.Distance(p.p,mid)).First();
                        if(Vector2.Distance(mid,existing.p)>200)
                        {
                            Debug.LogWarning("No existing engineered crossing near "+mid+"; routing on dry ground only.");
                            continue;
                        }
                        mid=existing.p;
                        dir=Vector2.Dot(existing.dir,dir)>=0?existing.dir:-existing.dir;
                    }
                    else if(refitting)
                    {
                        continue; // Do not paint a fictional bridge when refitting an existing scene.
                    }
                    float l=2,r=2;
                    while(l<60&&!Dry(mid-dir*l))l+=2;
                    while(r<60&&!Dry(mid+dir*r))r+=2;
                    if(l>=60||r>=60)continue;
                    var before=mid-dir*(l+4);var after=mid+dir*(r+4);
                    Route(cursor,before,half,paint,false);
                    roads.Add((before,after,half,paint)); // Bridge deck, not a road excavated through the channel.
                    cursor=after;
                }
                Route(cursor,b,half,paint,false);
            }
            else Route(a,b,half,paint,true);
        }
    }

    static void Street(Vector2 a, Vector2 b, float half, string paint, string prefix, int variants, float radius)
    {
        var path=Route(a,b,half,paint,true);
        if(path==null)return;
        for(int i=1;i<path.Count;i++)
        {
            var along=(path[i]-path[i-1]).normalized;var side=Vector2.Perpendicular(along);
            float length=Vector2.Distance(path[i-1],path[i]);
            foreach(int sign in new[]{-1,1})
                for(float t=radius;t<length;t+=Mathf.Max(4,radius))
                {
                    var at=path[i-1]+along*t+side*(sign*(half+radius+.8f));
                    var face=-side*sign;
                    Try(prefix+random.Next(variants),at,Mathf.Atan2(face.x,face.y)*Mathf.Rad2Deg,radius);
                }
        }
    }

    static void Scatter(string prefix, int variants, Vector2 centre, float inner, float outer, int count, float radius)
    {
        for (int i = 0, placed = 0; i < count * 25 && placed < count; i++)
        {
            float a = (float)random.NextDouble() * Mathf.PI * 2, d = Mathf.Lerp(inner, outer, Mathf.Sqrt((float)random.NextDouble()));
            var at = centre + P(Mathf.Cos(a), Mathf.Sin(a)) * d;
            var toCentre = centre - at;
            if (Try(variants > 0 ? prefix + random.Next(variants) : prefix, at, Mathf.Atan2(toCentre.x, toCentre.y) * Mathf.Rad2Deg, radius)) placed++;
        }
    }

    static void Fields(Vector2 centre, float inner, float outer, int count)
    {
        for (int i = 0, placed = 0; i < count * 25 && placed < count; i++)
        {
            float a = (float)random.NextDouble() * Mathf.PI * 2, d = Mathf.Lerp(inner, outer, (float)random.NextDouble());
            var at = centre + P(Mathf.Cos(a), Mathf.Sin(a)) * d;
            if (!Try("Field", at, 0, 11.5f)) continue;

            placed++;
        }
    }

    static void Ring(string key, Vector2 centre, float radius, float segment)
    {
        int count = Mathf.CeilToInt(Mathf.PI * 2 * radius / segment);
        for (int i = 0; i < count; i++)
        {
            float a = i * Mathf.PI * 2 / count;
            var at = centre + P(Mathf.Sin(a), Mathf.Cos(a)) * radius;
            if (Ground(at) < Sea + 1.5f || RiverDistance(at) < 8) continue;
            if (roads.Any(r => SegmentDistance(at, r.a, r.b) < r.half + 6)) continue;
            var bounds=PrefabBounds(key);
            if(contours.Footprint(at,a*Mathf.Rad2Deg,bounds,out float low,out float high)&&high-low<=SupportLimit(key,bounds))
                RegisterBuilding(Spawn(key,at,a*Mathf.Rad2Deg,high+.02f),key,bounds);
        }
    }

    // ---- Settlements ----

    static Action Named(string civilisation, string settlement, Action build) => () =>
    {
        var parent = world.Find(civilisation);
        if (parent == null) { parent = new GameObject(civilisation).transform; parent.SetParent(world); }
        group = new GameObject(settlement).transform;
        group.SetParent(parent);
        build();
    };

    // Select canon anchors without altering the terrain; returned actions adapt individual plots.
    static List<Action> Settlements()
    {
        const string Ember = "C01 Ember hearth-clans", Rivers = "C02 River covenant", Strait = "C03 Strait confederacy",
            Highland = "C04 Highland dominion", Free = "C05 Free hearth communities", Empire = "C06 First empire ruins";

        var city = Site(P(640, 1250), 150, 70);
        var forge = Site(P(1400, 1300), 75);
        var mine = Site(P(330, 1360), 50);
        var headwater = Site(P(830, 1560), 14, 30);
        var monastery = Site(P(875, 1370), 34, 40);
        var council = Site(P(1140, 830), 85, 40);
        var millford = Site(P(820, 620), 65, 40);
        var levee = Site(P(1200, 510), 65, 40);
        var estuary = Site(P(1100, 270), 55, 30);
        var crossroads = Site(P(1470, 750), 85);
        var border = Site(P(760, 990), 45);
        var sanctuary = Site(P(1330, 1060), 40);
        var ruins = Site(P(1580, 1090), 85);
        var capital = Site(P(2650, 950), 150, 40);
        var summit = P(2650, 1350);
        for (float z = 1250; z <= 1450; z += 8)
            for (float x = 2550; x <= 2750; x += 8)
                if (Ground(x, z) > Ground(summit)) summit = P(x, z);

        var court = Site(P(2480, 660), 55, 35);
        var cliffs = Site(P(2850, 620), 35, 35);

        Vector2 Harbour(float x, float z, int seaward, float radius)
        {
            return Coast(x, z, seaward);
        }
        var westPort = Harbour(1650, 880, 1, 75);
        var fishing = Harbour(1550, 430, 1, 45);
        var eastPort = Harbour(2550, 850, -1, 75);
        var eastFishing = Harbour(2560, 520, -1, 40);
        var westFort = Harbour(1650, 1360, 1, 40);
        var eastFort = Harbour(2600, 1650, -1, 40);
        Vector2 Inland(Vector2 shore, int seaward, float by) => shore - P(seaward * by, 0);

        var cityGate = city + P(0, -140);
        // Trade roads are registered first so that no building is placed across them.
        Road("dirt", 3, cityGate, city + P(20, -220), border, P(985, 940), council);
        Road("dirt", 3, city + P(-140, 0), mine);
        Road("dirt", 3, city + P(140, 0), P(985, 1230), forge);
        Road("dirt", 3, forge, sanctuary, ruins, crossroads);
        Road("dirt", 3, council, crossroads, Inland(westPort, 1, 70));
        Road("dirt", 3, council, P(1100, 650), levee, estuary);
        Road("dirt", 3, border, millford, P(1000, 560), levee);
        Road("dirt", 3, crossroads, Inland(fishing, 1, 45));
        Road("dirt", 2.5f, monastery, city + P(140, 0));
        Road("dirt", 2.5f, monastery, headwater);
        Road("dirt", 3, sanctuary, Inland(westFort, 1, 40));
        Road("dirt", 3, Inland(eastPort, -1, 70), capital, court, cliffs);
        Road("dirt", 2.5f, court, Inland(eastFishing, -1, 40));
        Road("dirt", 3, capital, P(2580, 1150), summit);
        Road("dirt", 3, P(2580, 1150), Inland(eastFort, -1, 40));

        var actions = new List<Action>();

        actions.Add(Named(Ember, "Hearthspire (Ember city)", () =>
        {
            patches.Add((city, P(8, 6), "paving"));
            Road("paving", 6.5f, cityGate, city + P(0, 88));
            Road("paving", 4.5f, city + P(-140, 0), city + P(140, 0));
            Put("EmberTemple", city + P(0, 114), 180, 25, "Temple of the First Flame");
            Put("GateArch", city + P(0, 52), 180, 13, "Market arch");
            Put("GateArch", cityGate, 180, 13, "City gates");
            Put("RecordsOffice", city + P(32, 22), 270, 11, "Records office");
            Put("Archive", city + P(-38, 26), 90, 13, "City archive");
            Put("WatchTower", city + P(78, 78), 225, 7, "Watchtower");
            Put("CommunalFurnace", city + P(-80, -46), 90, 10, "Communal furnace");
            Put("DetentionYard", city + P(74, -62), 270, 13, "Detention yard");
            Put("Refuge", city + P(-74, 62), 135, 11, "Refuge");
            Put("Graves", city + P(-106, 16), 90, 12, "Burial grounds");
            Put("Shrine", city + P(-112, 36), 90, 6, "Keeper of Passage shrine");
            Put("Well", city + P(-16, -16), 0, 3);
            for (int i = 0; i < 6; i++)
            {
                var z = -62 + i * 16;
                if (Mathf.Abs(z) < 10) continue;
                Try("ForgeStall" + random.Next(2), city + P(-11.5f, z), 90, 3.8f, .1f);
                Try("MarketStall" + random.Next(4), city + P(9.8f, z), 270, 2.6f, .1f);
            }
            for (int i = 0; i < 12; i++) Try("MarketStall" + random.Next(4), city + P(-28 + i % 6 * 11, i < 6 ? -13 : 13), i < 6 ? 0 : 180, 2.6f, .2f);
            // The burned district keeps its street plan but has lost its roofs.
            foreach (var at in new[] { P(42, -42), P(54, -30), P(64, -40), P(46, -26), P(58, -16), P(40, -57), P(72, -26) })
                Try("BurnedHouse" + random.Next(3), city + at, 90 * random.Next(4), 5.5f, .2f);
            patches.Add((city + P(54, -34), P(28, 28), "ash"));
            Street(cityGate + P(0, 14), city + P(0, -20), 9, "paving", "EmberHouse", 6, 5.5f);
            Street(city + P(0, 30), city + P(0, 88), 9, "paving", "EmberHouse", 6, 5.5f);
            Street(city + P(-132, 0), city + P(-22, 0), 4.5f, "paving", "EmberHouse", 6, 5.5f);
            Street(city + P(22, 0), city + P(132, 0), 4.5f, "paving", "EmberHouse", 6, 5.5f);
            foreach (var z in new[] { -44f, -88f, 44f })
            {
                Street(city + P(-105, z), city + P(-12, z), 3, "paving", "EmberHouse", 6, 5.5f);
                Street(city + P(12, z), city + P(105, z), 3, "paving", "EmberHouse", 6, 5.5f);
            }
            Scatter("EmberHouse", 6, city, 40, 132, 50, 5.6f);
            Ring("CityWall", city, 146, 10);
        }));

        actions.Add(Named(Ember, "Forge town", () =>
        {
            Put("CommunalFurnace", forge + P(0, 22), 180, 11, "Great furnace");
            Put("Shrine", forge + P(-36, 30), 135, 7, "Ancestral shrine");
            Put("Refuge", forge + P(34, 28), 225, 11, "Forge guild hall");
            for (int i = 0; i < 6; i++) Try("ForgeStall" + i % 2, forge + P(-30 + i * 12, -10), 0, 4);
            Street(forge + P(-65, -24), forge + P(65, -24), 4, "paving", "EmberHouse", 6, 5.5f);
            Scatter("EmberHouse", 6, forge, 25, 75, 20, 5.6f);
        }));

        actions.Add(Named(Ember, "Mining village", () =>
        {
            Put("MineHead", mine + P(-14, 24), 160, 9, "Mine head");
            Put("MineHead", mine + P(14, 28), 200, 9, "Mine head");
            Put("Well", mine, 0, 3);
            Scatter("EmberHouse", 6, mine, 12, 48, 14, 5.6f);
            patches.Add((mine, P(30, 30), "dirt"));
        }));

        actions.Add(Named(Ember, "Headwater shrine", () => Put("Shrine", headwater, 135, 6, "Contested headwater shrine")));

        actions.Add(Named(Rivers, "Waterfall monastery", () =>
        {
            Put("Monastery", monastery, 90, 24, "Monastery of the Living Waters");
            Scatter("RiverHouse", 4, monastery, 26, 55, 5, 6);
        }));

        actions.Add(Named(Rivers, "Confluence council town", () =>
        {
            patches.Add((council, P(8, 6), "paving"));
            Put("CouncilHall", council + P(4, 34), 180, 13, "Water council hall");
            Put("HealingHouse", council + P(44, 20), 270, 10, "Healing house");
            Put("Archive", council + P(48, -30), 270, 13, "Council archive");
            Put("WatchTower", council + P(-4, -48), 0, 6, "Signal tower");
            Put("Shrine", council + P(-34, 36), 90, 7, "Rain Mother shrine");
            for (int i = 0; i < 6; i++) Try("MarketStall" + i % 4, council + P(-14 + i % 3 * 12, i < 3 ? -7 : 9), i < 3 ? 0 : 180, 3);
            Street(council + P(-60, -22), council + P(75, -22), 3.5f, "paving", "RiverHouse", 4, 6);
            Scatter("RiverHouse", 4, council, 30, 95, 32, 6);
            Fields(council, 100, 170, 8);
        }));

        foreach (var (name, at, mill) in new[] { ("Millford village", millford, true), ("Levee village", levee, false) })
            actions.Add(Named(Rivers, name, () =>
            {
                Put("Well", at, 0, 3);
                Put("Shrine", at + P(0, 26), 180, 6, "Rain shrine");
                if (mill)
                {
                    var bank = river.Where(r => r.half > 9).OrderBy(r => Vector2.Distance(r.p, at)).First();
                    var out_ = (at - bank.p).normalized;
                    var spot = bank.p + out_ * (bank.half + 6);
                    occupied.Add((spot, 8));
                    // The wheel is on local +X, so local +X is turned towards the water.
                    Spawn("WaterMill", spot, Mathf.Atan2(out_.y, -out_.x) * Mathf.Rad2Deg, bank.level + .6f).name = "Water mill";
                }
                Put("Barn", at + P(-30, -6), 90, 9);
                Put("Barn", at + P(30, 8), 270, 9);
                Scatter("RiverHouse", 4, at, 14, 60, 15, 6);
                Fields(at, 65, 150, 14);
            }));

        actions.Add(Named(Rivers, "Estuary market", () =>
        {
            patches.Add((estuary, P(8, 6), "paving"));
            for (int i = 0; i < 12; i++) Try("MarketStall" + i % 4, estuary + P(-15 + i % 4 * 10, -10 + i / 4 * 10), i < 6 ? 0 : 180, 2.8f);
            Put("HealingHouse", estuary + P(0, 34), 180, 10, "Water stewards' house");
            Scatter("RiverHouse", 4, estuary, 26, 65, 14, 6);
            Fields(estuary, 70, 130, 6);
        }));

        void Port(string name, Vector2 shore, int seaward, bool major)
        {
            actions.Add(Named(Strait, name, () =>
            {
                float yaw = seaward > 0 ? 90 : 270;
                var centre = Inland(shore, seaward, major ? 68 : 44);
                var quay = Inland(shore, seaward, 6);
                for (int i = major ? -1 : 0; i <= (major ? 1 : 0); i++)
                {
                    var at = Coast(centre.x, shore.y + i * 34, seaward) - P(seaward * 4, 0);
                    Spawn("Pier", at, yaw, Sea + 1.3f);
                    occupied.Add((at, 6));
                    Road("dirt", 2.5f, at, centre);
                    Spawn("Ship", at + P(seaward * 34, 12), yaw, Sea);
                }
                if (major)
                {
                    var light = Coast(centre.x, shore.y - 82, seaward) - P(seaward * 9, 0);
                    Put("Lighthouse", light, yaw, 7, "Lighthouse", Mathf.Max(0, Sea + 2 - Ground(light)));
                    Put("TwinShrine", centre + P(0, 44), 180, 11, "Temple of the Twin Tides");
                    Put("CustomsPost", centre + P(-seaward * 34, 14), yaw, 9, "Port council house");
                    Put("Warehouse", centre + P(seaward * 30, 18), yaw, 10, "Warehouse");
                    Put("Warehouse", centre + P(seaward * 30, -20), yaw, 10, "Warehouse");
                    var yard = Coast(centre.x, shore.y + 66, seaward) - P(seaward * 14, 0);
                    Put("ShipFrame", yard, yaw, 11, "Shipyard");
                    patches.Add((centre, P(8, 6), "paving"));
                    for (int i = 0; i < 6; i++) Try("MarketStall" + i % 4, centre + P(-12 + i % 3 * 12, i < 3 ? -8 : 8), i < 3 ? 0 : 180, 3);
                    Street(centre + P(0, -62), centre + P(0, -16), 3.5f, "paving", "PortHouse", 6, 5);
                    Scatter("PortHouse", 6, centre, 18, 85, 42, 5);
                }
                else
                {
                    Put("Shrine", centre + P(0, 24), 180, 6, "Passage shrine");
                    Scatter("PortHouse", 6, centre, 8, 45, 12, 5);
                }
            }));
        }
        Port("Western harbour", westPort, 1, true);
        Port("Eastern harbour", eastPort, -1, true);
        Port("Fishing village", fishing, 1, false);
        Port("Eastern fishing village", eastFishing, -1, false);

        foreach (var (name, shore, seaward) in new[] { ("Western strait fort", westFort, 1), ("Eastern strait fort", eastFort, -1) })
            actions.Add(Named(Highland, name, () =>
            {
                Put("Fort", Inland(shore, seaward, 40), seaward > 0 ? 270 : 90, 22, "Strait fort");
                Put("CustomsPost", Inland(shore, seaward, 14), seaward > 0 ? 270 : 90, 9, "Customs post");
            }));

        actions.Add(Named(Highland, "Celestial capital", () =>
        {
            patches.Add((capital, P(8, 6), "paving"));
            Road("paving", 8, capital + P(0, -135), capital + P(0, 36));
            Road("paving", 5, capital + P(-135, 0), capital + P(135, 0));
            Put("Palace", capital + P(0, 78), 180, 40, "Celestial palace");
            Put("CoronationGround", capital + P(0, 8), 0, 17, "Coronation ground");
            Put("Court", capital + P(-52, 32), 90, 15, "Provincial court");
            Put("Academy", capital + P(58, 34), 270, 18, "Military academy");
            Put("Archive", capital + P(-56, -32), 90, 13, "Sacred archive");
            Put("WarEngine", capital + P(66, -34), 0, 7, "War engine");
            Put("Barracks", capital + P(68, -52), 0, 13, "Arsenal");
            Put("Barracks", capital + P(68, -20), 0, 13, "Arsenal");
            foreach (var z in new[] { -38f, -76f, -112f })
            {
                Street(capital + P(-108, z), capital + P(-14, z), 3.5f, "paving", "Manor", 4, 7);
                Street(capital + P(14, z), capital + P(108, z), 3.5f, "paving", "Manor", 4, 7);
            }
            Scatter("Manor", 4, capital, 70, 135, 24, 7);
            Ring("CityWall", capital, 148, 10);
            foreach (var x in new[] { -1, 1 })
                foreach (var z in new[] { -1, 1 }) Put("WatchTower", capital + P(x, z) * 104.6f, 0, 7);
        }));

        actions.Add(Named(Highland, "Summit observatory", () => Put("Observatory", summit, 180, 15, "Celestial observatory")));
        actions.Add(Named(Highland, "Border court town", () =>
        {
            Put("Court", court + P(0, 28), 180, 15, "Border court");
            Put("Barracks", court + P(-32, -4), 90, 13, "Garrison");
            Put("WatchTower", court + P(30, 8), 270, 7, "Watchtower");
            Scatter("Manor", 4, court, 14, 60, 10, 7);
        }));
        actions.Add(Named(Highland, "Cliff refuge", () =>
        {
            Put("Shrine", cliffs + P(0, 16), 180, 6, "Star Exile shrine");
            Scatter("FreeHouse", 4, cliffs, 8, 38, 8, 5.5f);
        }));

        actions.Add(Named(Free, "Free Hearth crossroads", () =>
        {
            patches.Add((crossroads, P(8, 6), "paving"));
            Put("AssemblyHall", crossroads + P(-4, 36), 180, 14, "Assembly hall");
            Put("Library", crossroads + P(-40, 10), 90, 13, "Common library");
            Put("Court", crossroads + P(42, 28), 225, 15, "Tribunal");
            Put("Refuge", crossroads + P(42, -26), 315, 11, "Guard hall");
            Put("Well", crossroads + P(8, -8), 0, 3);
            Put("Graves", crossroads + P(-48, -34), 0, 12, "Memorial");
            for (int i = 0; i < 10; i++) Try("MarketStall" + i % 4, crossroads + P(-20 + i % 5 * 10, i < 5 ? -16 : 10), i < 5 ? 0 : 180, 2.8f);
            Scatter("FreeHouse", 4, crossroads, 28, 88, 34, 5.5f);
            Fields(crossroads, 98, 160, 7);
            Ring("Palisade", crossroads, 105, 10);
        }));

        foreach (var (name, at) in new[] { ("River border refuge", border), ("Border sanctuary", sanctuary) })
            actions.Add(Named(Free, name, () =>
            {
                Put("Shrine", at, 0, 6, "Unbound Flame sanctuary");
                Put("Refuge", at + P(0, 24), 180, 10, "Refuge hall");
                Scatter("FreeHouse", 4, at, 14, 42, 11, 5.5f);
                Ring("Palisade", at, 52, 10);
            }));

        actions.Add(Named(Empire, "Burned imperial capital", () =>
        {
            patches.Add((ruins, P(70, 70), "ash"));
            patches.Add((ruins, P(8, 75), "paving"));
            Put("SerpentStatue", ruins, 180, 9, "Serpent Sovereign");
            Put("RuinArch", ruins + P(0, -54), 0, 9, "Broken triumphal arch");
            Put("VaultEntrance", ruins + P(0, 52), 180, 14, "Old dynasty vault");
            Put("RuinColumns", ruins + P(-30, 8), 90, 12, "Fallen temple");
            Put("RuinColumns", ruins + P(30, -6), 90, 12, "Fallen senate");
            Scatter("RuinWall", 0, ruins, 22, 90, 30, 7.5f);
            Scatter("RuinColumns", 0, ruins, 45, 85, 4, 12);
        }));
        return actions;
    }

    // ---- Terrain-following access and foundations ----

    static string worksFolder;
    static void StartWorks()
    {
        worksFolder="Assets/World/ContourWorks/"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmssfff");
        Directory.CreateDirectory(worksFolder);AssetDatabase.Refresh();
    }
    static Material ExistingMaterial(string key) =>
        AssetDatabase.LoadAssetAtPath<Material>(Root+"/Materials/"+key+".mat") ??
        throw new InvalidOperationException("Missing generated world material "+key);
    static void GeometryObject(Transform parent,string name,CovenantContourLayout.Geometry geometry,string material,bool collision)
    {
        if(geometry.Faces==0)return;
        var mesh=geometry.Mesh(name);AssetDatabase.CreateAsset(mesh,AssetDatabase.GenerateUniqueAssetPath(worksFolder+"/"+name+".asset"));
        var obj=new GameObject(name);obj.transform.SetParent(parent,false);
        obj.AddComponent<MeshFilter>().sharedMesh=mesh;obj.AddComponent<MeshRenderer>().sharedMaterial=ExistingMaterial(material);
        if(collision)obj.AddComponent<MeshCollider>().sharedMesh=mesh;
    }
    static void BuildContourWorks()
    {
        if(string.IsNullOrEmpty(worksFolder))StartWorks();
        var old=world.Find("Contour settlement works");
        if(old!=null)UnityEngine.Object.DestroyImmediate(old.gameObject);
        var works=new GameObject("Contour settlement works").transform;works.SetParent(world,false);
        foreach(var chunk in support.Chunks())GeometryObject(works,$"Foundation_{chunk.Key.Item1}_{chunk.Key.Item2}",chunk.Value,"ashlar",true);
        // Every steep, walkable route interval is assessed individually. No sculpted staircase
        // in the TerrainData, and no stairs on a designated cart road.
        var unique=new HashSet<string>();
        int flights=0, unsuitable=0;
        foreach(var edge in footways)
        {
            int n=Mathf.Max(1,Mathf.CeilToInt(Vector2.Distance(edge.a,edge.b)/4f));
            for(int i=0;i<n;i++)
            {
                var a=Vector2.Lerp(edge.a,edge.b,i/(float)n);var b=Vector2.Lerp(edge.a,edge.b,(i+1)/(float)n);
                float l=Vector2.Distance(a,b),ha=Ground(a)+.12f,hb=Ground(b)+.12f;
                if(l<.3f||Mathf.Abs(ha-hb)/l<CovenantContourLayout.StairGrade)continue;
                string key=$"{Mathf.RoundToInt((a.x+b.x)*2)}:{Mathf.RoundToInt((a.y+b.y)*2)}";
                if(!unique.Add(key))continue;
                if(contours.Flight(steps,a,b,ha,hb,1.8f)||contours.Flight(steps,a,b,ha,hb,1.1f))flights++;
                else unsuitable++;
            }
        }
        foreach(var chunk in steps.Chunks())GeometryObject(works,$"Stone_stairs_{chunk.Key.Item1}_{chunk.Key.Item2}",chunk.Value,"ashlar",true);
        Debug.Log($"COVENANT_CONTOUR_WORKS: {flights} stair flights; {unsuitable} irregular intervals left as natural footpaths; {failedRoutes} unresolved routes");
        worksFolder=null;
    }

    static int indexedBlockerCount=-1;
    static readonly Dictionary<(int,int),List<(Transform building,string key,Bounds bounds)>> blockerBins =
        new Dictionary<(int,int),List<(Transform,string,Bounds)>>();
    static bool OnBuilding(Vector2 point,Transform ignore)
    {
        if(indexedBlockerCount!=blockers.Count)
        {
            indexedBlockerCount=blockers.Count;blockerBins.Clear();
            foreach(var b in blockers)
            {
                float r=Mathf.Max(b.bounds.size.x,b.bounds.size.z)+3;
                var pos=b.building.position;
                for(int z=Mathf.FloorToInt((pos.z-r)/32);z<=Mathf.FloorToInt((pos.z+r)/32);z++)
                for(int x=Mathf.FloorToInt((pos.x-r)/32);x<=Mathf.FloorToInt((pos.x+r)/32);x++)
                {
                    var key=(x,z);
                    if(!blockerBins.TryGetValue(key,out var list))blockerBins[key]=list=new List<(Transform,string,Bounds)>();
                    list.Add(b);
                }
            }
        }
        if(!blockerBins.TryGetValue((Mathf.FloorToInt(point.x/32),Mathf.FloorToInt(point.y/32)),out var near))return false;
        foreach(var e in near)
        {
            if(e.building==ignore)continue;
            var p=P(e.building.position.x,e.building.position.z);
            float reach=Mathf.Max(e.bounds.size.x,e.bounds.size.z)+3;if((point-p).sqrMagnitude>reach*reach)continue;
            var local=CovenantContourLayout.Rotate(point-p,-e.building.eulerAngles.y)-CovenantContourLayout.Centre(e.bounds);
            var half=CovenantContourLayout.Half(e.bounds);
            if(Mathf.Abs(local.x)<half.x+.7f&&Mathf.Abs(local.y)<half.y+.7f)return true;
        }
        return false;
    }

    static List<CovenantStructureGeometry.Entrance> AccessPoints(Transform building,string key,Bounds bounds)
    {
        var doors=CovenantStructureGeometry.Entrances(building);
        if(doors.Count!=0)return doors;
        // Open stalls have no raised door threshold. Approach their front from the
        // actual ground surface, rather than interpreting their fabric canopy as a door.
        if(!key.StartsWith("ForgeStall",StringComparison.Ordinal)&&!key.StartsWith("MarketStall",StringComparison.Ordinal))return doors;
        var layout=BuildingInterior.On(building);
        var point=layout!=null?layout.Entrance:building.position+
            Quaternion.Euler(0,building.eulerAngles.y,0)*new Vector3(bounds.center.x,0,bounds.max.z+.4f);
        point.y=Ground(P(point.x,point.z));
        var forward=building.forward;forward.y=0;forward.Normalize();
        doors.Add(new CovenantStructureGeometry.Entrance{threshold=point,forward=forward,width=1.5f});
        return doors;
    }

    static void ConnectEntrances()
    {
        // Local town spines use measured doorway positions, not roof bounds.
        foreach(var town in entrances.GroupBy(e=>e.building.parent))
        {
            var nodes=town.SelectMany(e=>AccessPoints(e.building,e.key,e.bounds))
                .Select(d=>P(d.threshold.x,d.threshold.z)+P(d.forward.x,d.forward.z)*1.3f)
                .Where(p=>Dry(p)&&!OnBuilding(p,null)).Distinct().ToList();
            if(nodes.Count<2)continue;
            var centre=P(nodes.Average(p=>p.x),nodes.Average(p=>p.y));
            var connected=new List<Vector2>{nodes.OrderBy(p=>Vector2.Distance(p,centre)).First()};
            nodes.Remove(connected[0]);
            while(nodes.Count>0)
            {
                var next=nodes.OrderBy(p=>connected.Min(q=>Vector2.Distance(p,q))).First();
                nodes.Remove(next);
                foreach(var near in connected.OrderBy(p=>Vector2.Distance(p,next)).Take(3))
                {
                    if(Vector2.Distance(near,next)>65)break;
                    var path=contours.Route(near,next,true,p=>!OnBuilding(p,null));
                    if(path==null)continue;
                    for(int i=1;i<path.Count;i++){roads.Add((path[i-1],path[i],1.15f,"dirt"));footways.Add((path[i-1],path[i],true));}
                    break;
                }
                connected.Add(next);
            }
        }
        // Each building retained by the simulation gets a pedestrian approach, not a new
        // square plaza. Try an existing street first, then another nearby routed street.
        foreach(var e in entrances)
        {
            var doors=AccessPoints(e.building,e.key,e.bounds);
            if(doors.Count==0)
            {
                Debug.LogWarning("Entrance geometry unresolved: "+e.building.parent.name+"/"+e.building.name+" at "+e.building.position);
                continue;
            }
            foreach(var door in doors)
            {
                var front=P(door.threshold.x,door.threshold.z);
                var direction=P(door.forward.x,door.forward.z);
                float threshold=door.threshold.y;
                Vector2 start=front;
                bool landed=Mathf.Abs(threshold-Ground(front))<=.05f;
                for(float length=1.2f;!landed&&length<=24;length+=.4f)
                {
                    var toe=front+direction*length;
                    if(!Dry(toe)||OnBuilding(toe,e.building))continue;
                    if(contours.Flight(steps,toe,front,Ground(toe),threshold,Mathf.Clamp(door.width,1.2f,4)))
                    {start=toe;landed=true;}
                }
                if(!landed)
                {
                    failedRoutes++;
                    Debug.LogError("Entrance landing failed: "+e.building.parent.name+"/"+e.building.name+
                        " at "+door.threshold+"; threshold-ground="+(threshold-Ground(front))+" m");
                    continue;
                }
                bool connected=false;
                var nearby=roads.Select(r=>{
                    var d=r.b-r.a;return r.a+d*Mathf.Clamp01(Vector2.Dot(start-r.a,d)/Mathf.Max(.001f,d.sqrMagnitude));
                }).OrderBy(q=>(q-start).sqrMagnitude).Take(16).ToArray();
                foreach(var q in nearby)
                {
                    if(Vector2.Distance(start,q)>125)break;
                    if(Vector2.Distance(start,q)<.5f){connected=true;break;}
                    var path=contours.Route(start,q,true,p=>!OnBuilding(p,e.building));
                    if(path==null)continue;
                    for(int i=1;i<path.Count;i++){roads.Add((path[i-1],path[i],.85f,"dirt"));footways.Add((path[i-1],path[i],true));}
                    connected=true;break;
                }
                if(!connected){failedRoutes++;Debug.LogError("Disconnected entrance: "+e.building.parent.name+"/"+e.building.name+" at "+door.threshold);}
            }
        }
    }

    static void AdaptField(GameObject obj,Bounds bounds)
    {
        // Crop rows conform to the actual hillside rather than a horizontal rectangular slab.
        // The original field GameObject remains the workplace used by the economy.
        if(string.IsNullOrEmpty(worksFolder))StartWorks();
        var t=obj.transform;var centre=P(t.position.x,t.position.z);float yaw=t.eulerAngles.y;
        var geometry=new CovenantContourLayout.Geometry();
        for(float x=-bounds.extents.x+.5f;x<bounds.extents.x-.5f;x+=1.4f)
        for(float z=-bounds.extents.z;z<bounds.extents.z;z+=.8f)
        {
            Vector3 Point(float dx,float dz)
            {
                var p=centre+CovenantContourLayout.Rotate(P(bounds.center.x+x+dx,bounds.center.z+z+dz),yaw);
                return t.InverseTransformPoint(new Vector3(p.x,Ground(p)+.11f,p.y));
            }
            geometry.Quad(Point(-.38f,0),Point(-.38f,.8f),Point(.38f,.8f),Point(.38f,0));
        }
        var mesh=geometry.Mesh("Contour crop rows");
        AssetDatabase.CreateAsset(mesh,AssetDatabase.GenerateUniqueAssetPath(worksFolder+"/Crop rows.asset"));
        obj.GetComponent<MeshFilter>().sharedMesh=mesh;
        obj.GetComponent<MeshRenderer>().sharedMaterials=new[]{ExistingMaterial("crops")};
        var collider=obj.GetComponent<MeshCollider>();if(collider!=null)collider.enabled=false;
        var lod=obj.GetComponent<LODGroup>();if(lod!=null)lod.RecalculateBounds();
        patches.Add((centre,P(bounds.extents.x,bounds.extents.z),"soil"));
    }

    // Place one actual public house near a market only when an unused, road-accessible
    // natural plot exists. Never move an existing building, carve terrain, or build across a road.
    static List<(Transform obj,string key,Bounds bounds)> AddPublicHouses(IEnumerable<Transform> towns,
        IEnumerable<(Transform obj,string key,Bounds bounds)> buildings)
    {
        var added=new List<(Transform obj,string key,Bounds bounds)>();
        if(WorldArchitecture.Prefab("Inn")==null||roads.Count==0)return added;
        var all=buildings.GroupBy(b=>b.obj).Select(g=>g.First()).ToList();
        var bounds=PrefabBounds("Inn");float radius=new Vector2(bounds.extents.x,bounds.extents.z).magnitude;
        foreach(var town in towns)
        {
            if(town.parent.name.StartsWith("C06",StringComparison.Ordinal)||town.Cast<Transform>().Any(t=>
                BuildingInterior.On(t)?.Kind==BuildingInterior.Use.Inn||t.name=="Inn"||t.name=="Pub"))continue;
            var market=PopulationWorkplaces.Find(town,town.position,"marketstall","market stall");
            if(market==null)continue;
            var centre=P(market.position.x,market.position.z);
            bool Available(Vector2 point,float yaw)
            {
                foreach(var old in all)
                {
                    var offset=old.obj.position;var oldRadius=new Vector2(old.bounds.extents.x,old.bounds.extents.z).magnitude;
                    if(Vector2.Distance(point,P(offset.x,offset.z))<radius+oldRadius+.8f)return false;
                }
                float nearest=float.PositiveInfinity;
                foreach(var road in roads)
                {
                    float clearance=SegmentDistance(point,road.a,road.b)-road.half-radius;
                    if(clearance<.75f)return false;
                    nearest=Mathf.Min(nearest,clearance);
                }
                return nearest<18;
            }
            bool placed=false;
            for(float ring=14;ring<=52&&!placed;ring+=6)
            for(int i=0;i<16&&!placed;i++)
            {
                float angle=i*Mathf.PI/8;
                var wanted=centre+P(Mathf.Cos(angle),Mathf.Sin(angle))*ring;
                if(!Available(wanted,0))continue;
                var nearest=roads.OrderBy(r=>SegmentDistance(wanted,r.a,r.b)).First();
                var segment=nearest.b-nearest.a;
                var street=nearest.a+segment*Mathf.Clamp01(Vector2.Dot(wanted-nearest.a,segment)/Mathf.Max(.001f,segment.sqrMagnitude));
                var facing=street-wanted;
                float yaw=Mathf.Atan2(facing.x,facing.y)*Mathf.Rad2Deg;
                if(!contours.Plot(wanted,yaw,bounds,0,1.2f,Available,out var fit,out var rotation,out var floor))continue;
                group=town;
                var inn=Spawn("Inn",fit,rotation,floor);
                RegisterBuilding(inn,"Inn",bounds);
                var entry=(inn.transform,"Inn",bounds);
                all.Add(entry);added.Add(entry);placed=true;
            }
            if(!placed)Debug.LogWarning("No safe public-house plot near "+town.name+"; retain existing market service.");
        }
        return added;
    }

    static void SaveRegionalNetwork(IEnumerable<(Vector2 a,Vector2 b,float half,string paint)> regionalRoads,
        IEnumerable<(Vector2 a,Vector2 b,bool stairs)> regionalFootways)
    {
        CovenantSettlementTerrain.SaveRegionalNetwork(
            regionalRoads.Select(r=>new CovenantSettlementTerrain.Street(r.a,r.b,r.half,r.paint)),
            regionalFootways.Select(r=>new CovenantSettlementTerrain.Street(r.a,r.b,1.1f)));
    }

    static void ReportRetainedFootprint(Transform building,Vector2 rejected,string stage)
    {
        bool inWorld=rejected.x>=2&&rejected.y>=2&&rejected.x<TilesX*TileSize-2&&rejected.y<TilesZ*TileSize-2;
        string reason=!inWorld?"outside the land grid":Ground(rejected)<=Sea+.75f?"coastal or submerged sample":
            RiverDistance(rejected)<=1.2f?"river/channel margin":"not a suitable dry plot";
        Debug.LogWarning($"Retaining authored structure ({stage}): {building.parent.name}/{building.name} at {building.position}. Rejected footprint sample {rejected}: {reason}. No relocation or terrain excavation.",building);
    }

    // Both assembly and refit rebuild supports, fields and entrance geometry from the
    // finished TerrainData. Keep horizontal placement and the authored floor/door offsets.
    static void BindFinishedTerrain(Terrain[,] terrains, IEnumerable<(Transform building,string key,Bounds bounds)> buildings,
        IReadOnlyDictionary<Transform,Pose> authored=null,HashSet<Transform> retained=null)
    {
        finishedTerrain=terrains.Cast<Terrain>().ToArray();
        support=new CovenantContourLayout.Geometry(); steps=new CovenantContourLayout.Geometry();
        entrances.Clear(); blockers.Clear(); indexedBlockerCount=-1;
        foreach(var b in buildings)
        {
            var point=P(b.building.position.x,b.building.position.z);
            bool keep=retained!=null&&retained.Contains(b.building);
            if(!keep)
            {
                if(contours.Footprint(point,b.building.eulerAngles.y,b.bounds,out float low,out float high,out var rejected))
                {
                    var position=b.building.position;
                    position.y=b.key=="GateArch"?Ground(point):high+.035f;
                    b.building.position=position;
                }
                else
                {
                    // A new world still enforces strict plot placement. A refit never
                    // fails or relocates an existing authored building on this basis.
                    if(retained==null)throw new InvalidOperationException("Final terrain footprint invalid: "+b.building.parent.name+"/"+b.building.name+" at "+rejected);
                    retained.Add(b.building);keep=true;
                    if(authored!=null&&authored.TryGetValue(b.building,out var pose))
                        b.building.SetPositionAndRotation(pose.position,pose.rotation);
                    ReportRetainedFootprint(b.building,rejected,"final terrain");
                }
            }
            if(!keep||authored!=null&&authored.ContainsKey(b.building))
                PrefabUtility.RecordPrefabInstancePropertyModifications(b.building);
            if(b.key=="Field")
            {
                if(!keep)AdaptField(b.building.gameObject,b.bounds);
                blockers.Add((b.building,b.key,b.bounds));
            }
            else RegisterBuilding(b.building.gameObject,b.key,b.bounds,keep);
        }
    }

    // ---- Existing scene: keep its identities, replace its flat-earth construction ----

    [MenuItem("Covenant/World/Refit Settlements to Landscape")]
    public static void RefitSettlements()
    {
        CovenantPrefabLibraryAudit.RequireIdle();
        CovenantTerrainWeatherBinding.RequireShaders();
        if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
        var scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
        world=scene.GetRootGameObjects().Single(g=>g.name==WorldName).transform;
        refitting=true;ResetLayout();LoadHeights();worksFolder=null;
        var terrains=new Terrain[TilesX,TilesZ];var oldHeight=new float[GridW,GridH];
        var regionalTiles=world.Find("Terrain").GetComponentsInChildren<Terrain>(true);
        CovenantTerrainHeightBinding.Validate(regionalTiles.ToList());
        if(regionalTiles.Length!=TilesX*TilesZ)
            throw new InvalidOperationException($"Regional grid expects {TilesX} x {TilesZ} terrain objects ({TilesX*TilesZ}), found {regionalTiles.Length}. Check scene tile layout before refitting.");
        foreach(var terrain in regionalTiles)
        {
            int x=Mathf.RoundToInt(terrain.transform.position.x/TileSize),z=Mathf.RoundToInt(terrain.transform.position.z/TileSize);
            if(x<0||x>=TilesX||z<0||z>=TilesZ||terrains[x,z]!=null||terrain.terrainData==null||(terrain.terrainData.heightmapResolution!=257&&terrain.terrainData.heightmapResolution!=1025&&terrain.terrainData.heightmapResolution!=2049)||
                (terrain.terrainData.size-new Vector3(TileSize,MaxHeight,TileSize)).sqrMagnitude>.01f)
                throw new InvalidOperationException("Unexpected terrain layout: "+terrain.name);
            if((terrain.terrainData.alphamapResolution!=AlphaRes&&terrain.terrainData.alphamapResolution!=1024&&terrain.terrainData.alphamapResolution!=2048)||
                !CovenantLandscapeRelief.ValidLayers(terrain.terrainData.terrainLayers))
                throw new InvalidOperationException("Unexpected terrain paint layout: "+terrain.name);
            terrains[x,z]=terrain;
            var regional=AssetDatabase.LoadAssetAtPath<TerrainData>($"Assets/World/SettlementContours/regional_{x}_{z}.asset")??terrain.terrainData;
            int resolution=regional.heightmapResolution;
            var h=regional.GetHeights(0,0,resolution,resolution);int stride=(resolution-1)/256;
            for(int j=0;j<TileRes;j++)for(int i=0;i<TileRes;i++)oldHeight[x*256+i,z*256+j]=h[j*stride,i*stride]*MaxHeight;
        }
        if(terrains.Cast<Terrain>().Any(t=>t==null))throw new InvalidOperationException("Missing terrain tiles");
        if(regionalTiles.Select(t=>t.terrainData).Distinct().Count()!=regionalTiles.Length)
            throw new InvalidOperationException("Regional tiles share TerrainData; refit would overwrite another tile.");
        // Preserve the actual existing water surface and small channel/bank corridor, not the
        // city pads, the obsolete roads or the broad old river valley.
        var channel=world.Find("River");
        if(channel==null||channel.GetComponent<MeshFilter>()==null)throw new InvalidOperationException("Missing river surface");
        var vertices=channel.GetComponent<MeshFilter>().sharedMesh.vertices;var retain=new float[GridW,GridH];
        for(int i=0;i+1<vertices.Length;i+=2)
        {
            Vector3 a=channel.TransformPoint(vertices[i]),b=channel.TransformPoint(vertices[i+1]),m=(a+b)*.5f;
            var p=P(m.x,m.z);float half=Vector2.Distance(P(a.x,a.z),P(b.x,b.z))/2;
            river.Add((p,m.y-.05f,half));
            Each(p,half+18,(x,z,d)=>retain[x,z]=Mathf.Max(retain[x,z],1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(half+3,half+18,d))));
        }
        var crossings=world.Find("River crossings");
        if(crossings!=null)foreach(Transform bridge in crossings)
        {
            var p=P(bridge.position.x,bridge.position.z);
            crossingAnchors.Add((p,P(bridge.forward.x,bridge.forward.z).normalized));
            Each(p,25,(x,z,d)=>retain[x,z]=Mathf.Max(retain[x,z],1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(17,25,d))));
        }
        for(int z=0;z<GridH;z++)for(int x=0;x<GridW;x++)height[x,z]=oldHeight[x,z]; // Preserve existing regional geography during settlement correction.
        CovenantInlandElevation.ApplyRequested(height);

        var towns=world.Cast<Transform>().Where(r=>r.name.StartsWith("C0",StringComparison.Ordinal)).SelectMany(r=>r.Cast<Transform>()).ToArray();
        if(towns.Length<20)throw new InvalidOperationException("Existing settlement hierarchy missing");
        var buildings=new List<(Transform obj,string key,Bounds bounds)>();
        foreach(var town in towns)foreach(Transform child in town)
        {
            if(!CovenantStructureGeometry.TryGetBuildingKey(child,out var key))continue;
            buildings.Add((child,key,CovenantStructureGeometry.BoundsInRoot(child)));
        }
        if(buildings.Count<100)throw new InvalidOperationException("Existing authored building inventory incomplete");
        // Retain the authored trade connections after fitting; do not execute the settlement-spawning actions.
        var placement=new List<(Transform obj,string key,Bounds bounds,Vector3 position,float yaw,float reserve)>();
        var authored=buildings.ToDictionary(b=>b.obj,b=>new Pose(b.obj.position,b.obj.rotation));
        var retained=new HashSet<Transform>();
        var fixedWater=new HashSet<string>{"Ship","Pier","WaterMill","Bridge"};
        foreach(var b in buildings.Where(b=>fixedWater.Contains(b.key)&&b.key!="Ship"))
        {
            var q=P(b.obj.position.x,b.obj.position.z);
            Each(q,12,(ix,iz,d)=>height[ix,iz]=Mathf.Lerp(height[ix,iz],oldHeight[ix,iz],1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(4,12,d))));
        }
        foreach(var b in buildings.OrderByDescending(b=>b.bounds.size.x*b.bounds.size.z))
        {
            var p=P(b.obj.position.x,b.obj.position.z);float yaw=b.obj.eulerAngles.y;
            float reserve=Mathf.Max(1,Mathf.Max(b.bounds.extents.x,b.bounds.extents.z)*.83f);
            if(fixedWater.Contains(b.key))continue;
            if(!contours.Footprint(p,yaw,b.bounds,out float lower,out float upper,out var rejected))
            {
                // The dry AABB check is a new-plot rule, not permission to destroy or
                // move an existing coastal, riverbank or overhanging structure.
                retained.Add(b.obj);
                ReportRetainedFootprint(b.obj,rejected,"regional terrain");
                placement.Add((b.obj,b.key,b.bounds,b.obj.position,yaw,reserve));
                continue;
            }
            placement.Add((b.obj,b.key,b.bounds,new Vector3(p.x,upper+.035f,p.y),yaw,reserve));
        }

        bool hasSavedNetwork=CovenantSettlementTerrain.TryReadRegionalNetwork(out var savedRoads,out var savedFootways);
        // No asset or scene mutation has occurred before the plot preflight finishes.
        string backup=Path.Combine("Logs","ContourSettlementRefit",DateTime.UtcNow.ToString("yyyyMMdd-HHmmssfff"));
        Directory.CreateDirectory(backup);
        AssetDatabase.SaveAssets();
        File.Copy(ScenePath,Path.Combine(backup,"GameWorld.before.unity"));
        foreach(var t in terrains)
            File.Copy(AssetDatabase.GetAssetPath(t.terrainData),Path.Combine(backup,Path.GetFileName(AssetDatabase.GetAssetPath(t.terrainData))));
        try
        {
            StartWorks();
            foreach(var b in placement)
            {
                bool keep=retained.Contains(b.obj);
                if(!keep)b.obj.SetPositionAndRotation(b.position,Quaternion.Euler(0,b.yaw,0));
                if(b.key=="Field")blockers.Add((b.obj,b.key,b.bounds));
                else RegisterBuilding(b.obj.gameObject,b.key,b.bounds,keep);
                if(b.key.StartsWith("BurnedHouse"))patches.Add((P(b.position.x,b.position.z),P(7,7),"ash"));
            }
            // Recompute local approaches from the actual relocated buildings. Keep each town's
            // existing population hierarchy, prefab instances, quest names and object IDs.
            roads.Clear();footways.Clear();failedRoutes=0;
            if(hasSavedNetwork)
            {
                roads.AddRange(savedRoads.Select(r=>(r.a,r.b,r.half,r.paint)));
                footways.AddRange(savedFootways.Select(r=>(r.a,r.b,true)));
            }
            else Settlements(); // Bootstrap a plan only when no regional network is saved.
            foreach(var inn in AddPublicHouses(towns,buildings))
                placement.Add((inn.obj,inn.key,inn.bounds,inn.obj.position,inn.obj.eulerAngles.y,
                    Mathf.Max(1,Mathf.Max(inn.bounds.extents.x,inn.bounds.extents.z)*.83f)));
            var regionalRoads=roads.ToArray();
            var regionalFootways=footways.ToArray();
            int regionalFailures=failedRoutes;
            ConnectEntrances(); // Plan the local grading corridors on the regional surface.
            // Final local terrain must exist before foundations or entrance flights are built.
            CovenantSettlementTerrain.DisconnectNeighbors(terrains.Cast<Terrain>().ToArray());
            for(int z=0;z<TilesZ;z++)for(int x=0;x<TilesX;x++)
            {
                var terrain=terrains[x,z];var data=terrain.terrainData;var samples=new float[TileRes,TileRes];
                for(int j=0;j<TileRes;j++)for(int i=0;i<TileRes;i++)samples[j,i]=height[x*256+i,z*256+j]/MaxHeight;
                data.heightmapResolution=TileRes;data.size=new Vector3(TileSize,MaxHeight,TileSize);
                data.SetHeights(0,0,samples);terrain.Flush();EditorUtility.SetDirty(data);
            }
            CovenantSettlementTerrain.Apply(world,CovenantSettlementTerrain.RequestedSpacing,roads.Select(r=>new CovenantSettlementTerrain.Street(r.a,r.b,r.half,r.paint)),true);
            BindFinishedTerrain(terrains,placement.Select(b=>(b.obj,b.key,b.bounds)),authored,retained);
            roads.Clear(); roads.AddRange(regionalRoads);
            footways.Clear(); footways.AddRange(regionalFootways);
            failedRoutes=regionalFailures;
            ConnectEntrances();BuildContourWorks();
            Paint(terrains);
            // The dressing pass can regenerate these props later; resnap the existing ones so
            // that they do not hover at the old platform elevation.
            foreach(var town in towns)
            {
                var dressing=town.Find("Settlement dressing (generated)");
                if(dressing==null)continue;
                foreach(Transform prop in dressing)
                {
                    var p=prop.position;var q=P(p.x,p.z);
                    if(!Dry(q)||OnBuilding(q,null)){prop.gameObject.SetActive(false);continue;}
                    prop.position=new Vector3(p.x,Ground(q),p.z);
                }
            }
            foreach(var root in scene.GetRootGameObjects().Where(g=>g.name=="Trivium People"||g.CompareTag("Player")))
            {
                var actors=root.GetComponentsInChildren<CharacterController>(true).Select(c=>c.transform)
                    .Concat(root.GetComponentsInChildren<PopulationMember>(true).Select(m=>m.transform))
                    .Concat(root.GetComponentsInChildren<UnityEngine.AI.NavMeshAgent>(true).Select(a=>a.transform)).Distinct();
                foreach(var actor in actors)
                {
                    var p=actor.position;var q=P(p.x,p.z);
                    if(!Dry(q)||OnBuilding(q,null))
                    {
                        bool found=false;
                        for(float r=2;r<=28&&!found;r+=2)for(int i=0;i<16;i++)
                        {
                            var candidate=q+P(Mathf.Cos(i*Mathf.PI/8),Mathf.Sin(i*Mathf.PI/8))*r;
                            if(!Dry(candidate)||OnBuilding(candidate,null))continue;
                            q=candidate;found=true;break;
                        }
                        if(!found){Debug.LogWarning("Unable to safely resnap spawn "+actor.name);continue;}
                    }
                    actor.position=new Vector3(q.x,Ground(q)+.12f,q.y);
                }
            }
            Physics.SyncTransforms();
            CovenantSettlementDressing.GenerateForests(scene);
            if(AssetDatabase.LoadAssetAtPath<TerrainLayer>(Root+"/Layers/"+CovenantLandscapeRelief.ForestLayer+".terrainlayer")!=null)
                CovenantLandscapeRelief.Apply(terrains.Cast<Terrain>().ToArray(),roads.Select(r=>new CovenantSettlementTerrain.Street(r.a,r.b,r.half,r.paint)));
            EditorSceneManager.MarkSceneDirty(scene);
            CovenantTerrainWeatherBinding.Refresh(terrains.Cast<Terrain>().ToList());
            CovenantGroundAnchors.Refresh();
            if(!EditorSceneManager.SaveScene(scene))throw new InvalidOperationException("Unable to save refit scene");
            SaveRegionalNetwork(regionalRoads,regionalFootways);
            AssetDatabase.SaveAssets();
            Debug.Log($"COVENANT_SETTLEMENT_CONTOURS_APPLIED: {placement.Count-retained.Count} structures fitted, {retained.Count} unsuitable footprints retained at their authored positions, {failedRoutes} unresolved route intervals. Backup: {backup}");
        }
        catch
        {
            Debug.LogError("Refit did not complete. Close Unity and restore GameWorld.before.unity and TerrainData files from "+backup);
            throw;
        }
        finally {refitting=false;}
    }

    [MenuItem("Covenant/World/Verify Contour Planner")]
    public static void VerifyContourPlanner()
    {
        // A ridge where a straight path is too steep, but an alternative contour exists.
        float GroundTest(Vector2 p)=>30+Mathf.Max(0,12-Mathf.Abs(p.x-50)*1.2f)*Mathf.Clamp01((35-p.y)/15);
        var test=new CovenantContourLayout(GroundTest,p=>p.x>=0&&p.y>=0&&p.x<100&&p.y<100);
        var a=P(15,15);var b=P(85,15);var route=test.Route(a,b,false);
        if(route==null||route.Count<3||!route.Zip(route.Skip(1),(x,y)=>test.Edge(x,y,CovenantContourLayout.CartGrade)).All(ok=>ok))
            throw new InvalidOperationException("Contour cart route regression");
        var water=new CovenantContourLayout(p=>30,p=>p.x<45||p.x>55);
        if(water.Route(a,b,false)!=null)throw new InvalidOperationException("Route crossed water");
        var ramp=new CovenantContourLayout(p=>30+p.x*.3f,p=>true);var geo=new CovenantContourLayout.Geometry();
        if(!ramp.Flight(geo,P(10,10),P(14,10),33.12f,34.32f,1.2f)||geo.Faces<12)
            throw new InvalidOperationException("Physical stair generation regression");
        if(ramp.Flight(new CovenantContourLayout.Geometry(),P(10,10),P(11,10),33,36,1.2f))
            throw new InvalidOperationException("Unsafe stair accepted");
        Debug.Log("COVENANT_CONTOUR_PLANNER_VERIFIED");
    }

    // ---- Presentation ----

    static void Atmosphere(UnityEngine.SceneManagement.Scene scene)
    {
        var sun = scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<Light>()).FirstOrDefault(l => l.type == LightType.Directional);
        if (sun != null)
        {
            sun.transform.rotation = Quaternion.Euler(38, -35, 0);
            sun.color = new Color(1, .92f, .8f);
            sun.intensity = 1.2f;
            sun.shadows = LightShadows.Soft;
        }
        var skyPath = Root + "/Materials/sky.mat";
        var sky = new Material(Shader.Find("Skybox/Procedural"));
        sky.SetFloat("_AtmosphereThickness", .85f);
        AssetDatabase.CreateAsset(sky, skyPath);
        RenderSettings.skybox = sky;
        RenderSettings.sun = sun;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(.56f, .64f, .76f);
        RenderSettings.ambientEquatorColor = new Color(.48f, .46f, .44f);
        RenderSettings.ambientGroundColor = new Color(.25f, .22f, .19f);
        // Natural three-point lighting; no distance-tint fog in the assembled scene.
        RenderSettings.fog = false;
        var camera = scene.GetRootGameObjects().Select(o => o.GetComponent<Camera>()).FirstOrDefault(c => c != null);
        var gate = world.Find("C01 Ember hearth-clans/Hearthspire (Ember city)/Market arch");
        if (camera != null && gate != null)
        {
            camera.transform.SetPositionAndRotation(gate.position + new Vector3(0, 3.2f, -46), Quaternion.Euler(-4, 0, 0));
            camera.farClipPlane = 4000;
        }
    }

    /// <summary>Renders preview images of the settlements to Logs/WorldPreviews. Needs a graphics device.</summary>
    public static void Capture()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = scene.GetRootGameObjects().First(o => o.name == WorldName).transform;
        Directory.CreateDirectory("Logs/WorldPreviews");
        var camera = new GameObject("Preview camera").AddComponent<Camera>();
        camera.farClipPlane = 6000;
        camera.fieldOfView = 55;
        var target = new RenderTexture(1280, 720, 24) { antiAliasing = 4 };
        var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        camera.targetTexture = target;

        void Shot(string name, Vector3 from, Vector3 at)
        {
            camera.transform.position = from;
            camera.transform.LookAt(at);
            camera.Render();
            camera.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            File.WriteAllBytes("Logs/WorldPreviews/" + name + ".jpg", image.EncodeToJPG(85));
        }

        foreach (Transform civilisation in root)
            foreach (Transform settlement in civilisation)
            {
                var renderers = settlement.GetComponentsInChildren<MeshRenderer>();
                if (renderers.Length == 0 || civilisation.name == "Terrain" || civilisation.name == "River crossings") continue;
                var bounds = renderers[0].bounds;
                foreach (var r in renderers) bounds.Encapsulate(r.bounds);
                float size = Mathf.Clamp(Mathf.Max(bounds.extents.x, bounds.extents.z), 30, 190);
                Shot(settlement.name, bounds.center + new Vector3(-size * .7f, size * .85f, -size * 1.25f), bounds.center);
            }
        var gate = root.Find("C01 Ember hearth-clans/Hearthspire (Ember city)/Market arch").position;
        Shot("Hearthspire street", gate + new Vector3(0, 3.2f, -46), gate + new Vector3(0, 7, 0));
        bool fog = RenderSettings.fog;
        RenderSettings.fog = false;
        Shot("World overview", new Vector3(1536, 1700, -900), new Vector3(1536, 0, 1000));
        RenderSettings.fog = fog;

        RenderTexture.active = null;
        camera.targetTexture = null;
        UnityEngine.Object.DestroyImmediate(camera.gameObject);
        UnityEngine.Object.DestroyImmediate(target);
        UnityEngine.Object.DestroyImmediate(image);
    }
}


