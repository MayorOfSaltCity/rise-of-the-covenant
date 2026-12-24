using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Covenant.WorldBuilding;
using Covenant.Weathering;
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
        random = new Random(1107);
        roads.Clear(); occupied.Clear(); river.Clear(); patches.Clear();
        LoadHeights();
        Each(VolcanoProfile.Centre, VolcanoProfile.Radius, (i,j,d) => height[i,j]=VolcanoProfile.Height(i*Cell,j*Cell,height[i,j]));

        if (AssetDatabase.IsValidFolder(Root)) AssetDatabase.DeleteAsset(Root);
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
        Bridges();
        Paint(terrains);
        CovenantSettlementDressing.GenerateForests(scene);
        Atmosphere(scene);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("World assembled: " + world.GetComponentsInChildren<MeshFilter>().Length + " structures.");
    }

    // ---- Terrain ----

    static void LoadHeights()
    {
        height = new float[GridW, GridH];
        for (int tz = 0; tz < TilesZ; tz++)
            for (int tx = 0; tx < TilesX; tx++)
            {
                var bytes = File.ReadAllBytes($"Assets/World/Heightmaps/tile_{tx}_{tz}.r16");
                if (bytes.Length != TileRes * TileRes * 2) throw new InvalidDataException($"tile_{tx}_{tz}.r16 has an unexpected size.");
                for (int j = 0; j < TileRes; j++)
                    for (int i = 0; i < TileRes; i++)
                    {
                        int o = (j * TileRes + i) * 2;
                        height[tx * 256 + i, tz * 256 + j] = (bytes[o] | bytes[o + 1] << 8) / 65535f * MaxHeight;
                    }
            }
    }

    static float Ground(float x, float z)
    {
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

    static float RiverDistance(Vector2 p)
    {
        float best = float.MaxValue;
        foreach (var r in river)
            if (Mathf.Abs(r.p.x - p.x) < 120 && Mathf.Abs(r.p.y - p.y) < 120)
                best = Mathf.Min(best, Vector2.Distance(r.p, p) - r.half);
        return best;
    }

    /// <summary>Picks the flattest dry ground near the wanted position and levels a building pad there.</summary>
    static Vector2 Site(Vector2 wanted, float radius, float search = 50)
    {
        var best = wanted;
        float score = float.MaxValue;
        for (float dz = -search; dz <= search; dz += 10)
            for (float dx = -search; dx <= search; dx += 10)
            {
                var c = wanted + P(dx, dz);
                float low = float.MaxValue, high = float.MinValue, penalty = 0;
                for (int a = 0; a < 16; a++)
                {
                    var q = c + P(Mathf.Cos(a * Mathf.PI / 8), Mathf.Sin(a * Mathf.PI / 8)) * radius * (a % 2 == 0 ? .8f : .45f);
                    float h = Ground(q);
                    low = Mathf.Min(low, h); high = Mathf.Max(high, h);
                    if (h < Sea + 1.5f) penalty += 8;
                }
                if (Ground(c) < Sea + 2) penalty += 100;
                if (RiverDistance(c) < radius * .35f) penalty += 60;
                float value = high - low + penalty + P(dx, dz).magnitude * .03f;
                if (value < score) { score = value; best = c; }
            }
        Level(best, radius);
        return best;
    }

    static void Level(Vector2 centre, float radius)
    {
        float sum = 0; int count = 0;
        Each(centre, radius * .7f, (i, j, d) => { if (height[i, j] > Sea + 1) { sum += height[i, j]; count++; } });
        float target = Mathf.Max(Sea + 3, count > 0 ? sum / count : Sea + 3);
        Each(centre, radius * 1.7f, (i, j, d) =>
        {
            if (height[i, j] <= Sea + .5f) return;
            float blend = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(radius, radius * 1.7f, d));
            var p = P(i * Cell, j * Cell);
            blend *= Mathf.InverseLerp(4, 22, RiverDistance(p));
            height[i, j] = Mathf.Lerp(height[i, j], target, blend);
        });
    }

    static Vector2 Coast(float x, float z, int direction)
    {
        for (int i = 0; i < 600 && Ground(x, z) > Sea + 1; i++) x += direction * 2;
        return P(x, z);
    }

    static Terrain[,] BuildTerrain()
    {
        var terrains = new Terrain[TilesX, TilesZ];
        var layers = new[] { "grass", "sand", "rock", "ash", "soil", "dirt", "paving" }.Select(WorldTextures.Layer).ToArray();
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
                AssetDatabase.CreateAsset(data, $"{Root}/Terrain/tile_{tx}_{tz}.asset");
                data.terrainLayers = layers;
                var obj = Terrain.CreateTerrainGameObject(data);
                obj.name = $"Terrain_{tx}_{tz}";
                obj.transform.SetParent(parent);
                obj.transform.position = new Vector3(tx * TileSize, 0, tz * TileSize);
                terrains[tx, tz] = obj.GetComponent<Terrain>();
                terrains[tx, tz].heightmapPixelError = 6;
                terrains[tx, tz].basemapDistance = 900;
                terrains[tx, tz].materialTemplate = TerrainMaterial();
            }
        for (int z = 0; z < TilesZ; z++)
            for (int x = 0; x < TilesX; x++)
                terrains[x, z].SetNeighbors(x > 0 ? terrains[x - 1, z] : null, z + 1 < TilesZ ? terrains[x, z + 1] : null,
                    x + 1 < TilesX ? terrains[x + 1, z] : null, z > 0 ? terrains[x, z - 1] : null);
        return terrains;
    }

    static Material TerrainMaterial()
    {
        var path = Root + "/Materials/terrain.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;
        material = new Material(Shader.Find("Nature/Terrain/Standard"));
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
    {
        var ab = b - a;
        return Vector2.Distance(p, a + ab * Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(.001f, ab.sqrMagnitude)));
    }

    static void Paint(Terrain[,] terrains)
    {
        var names = new List<string> { "grass", "sand", "rock", "ash", "soil", "dirt", "paving" };
        for (int tz = 0; tz < TilesZ; tz++)
            for (int tx = 0; tx < TilesX; tx++)
            {
                var data = terrains[tx, tz].terrainData;
                var map = new float[AlphaRes, AlphaRes, names.Count];
                var bounds = new Rect(tx * TileSize - 20, tz * TileSize - 20, TileSize + 40, TileSize + 40);
                var nearRoads = roads.Where(r => Rect.MinMaxRect(Mathf.Min(r.a.x, r.b.x), Mathf.Min(r.a.y, r.b.y), Mathf.Max(r.a.x, r.b.x) + 1, Mathf.Max(r.a.y, r.b.y) + 1).Overlaps(bounds)).ToArray();
                var nearPatches = patches.Where(q => bounds.Overlaps(new Rect(q.centre - q.half, q.half * 2))).ToArray();
                for (int j = 0; j < AlphaRes; j++)
                    for (int i = 0; i < AlphaRes; i++)
                    {
                        float x = (tx + (i + .5f) / AlphaRes) * TileSize, z = (tz + (j + .5f) / AlphaRes) * TileSize;
                        var p = P(x, z);
                        float h = Ground(x, z), slope = data.GetSteepness((i + .5f) / AlphaRes, (j + .5f) / AlphaRes);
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
                            if (amount <= 0) return;
                            for (int k = 0; k < weight.Length; k++) weight[k] *= 1 - amount;
                            weight[layer] += amount;
                        }
                        foreach (var q in nearPatches)
                        {
                            var d = p - q.centre;
                            float edge = Mathf.Min(q.half.x - Mathf.Abs(d.x), q.half.y - Mathf.Abs(d.y)) + noise * 8;
                            Cover(names.IndexOf(q.paint), Mathf.InverseLerp(0, 4, edge));
                        }
                        foreach (var r in nearRoads)
                            Cover(names.IndexOf(r.paint), 1 - Mathf.InverseLerp(r.half, r.half + 2.5f, SegmentDistance(p, r.a, r.b) + noise * 2));
                        float volcanicRock=VolcanoProfile.BareRockMask(x,z);
                        if(volcanicRock>0)
                        {
                            float ashPortion=VolcanoProfile.AshFraction(x,z);
                            for(int k=0;k<weight.Length;k++)weight[k]*=1-volcanicRock;
                            weight[2]+=volcanicRock*(1-ashPortion);weight[3]+=volcanicRock*ashPortion;
                        }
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

    /// <summary>Places a landmark and reserves its footprint.</summary>
    static GameObject Put(string key, Vector2 at, float yaw, float reserve, string label = null, float lift = 0)
    {
        occupied.Add((at, reserve));
        var obj = Spawn(key, at, yaw, Ground(at) + lift);
        if (label != null) obj.name = label;
        return obj;
    }

    /// <summary>Places a repeatable building only where it fits on dry, clear, reasonably level ground.</summary>
    static bool Try(string key, Vector2 at, float yaw, float radius, float roadGap = .6f)
    {
        float y = Ground(at);
        if (y < Sea + 1.5f || RiverDistance(at) < radius + 3) return false;
        foreach (var offset in new[] { P(1, 0), P(-1, 0), P(0, 1), P(0, -1) })
            if (Mathf.Abs(Ground(at + offset * radius) - y) > 2.8f) return false;
        if (occupied.Any(o => Vector2.Distance(o.centre, at) < o.radius + radius)) return false;
        if (roads.Any(r => SegmentDistance(at, r.a, r.b) < r.half + radius * roadGap)) return false;
        occupied.Add((at, radius));
        Spawn(key, at, yaw, y);
        return true;
    }

    static Vector2 Turn(Vector2 centre, float yaw, float right, float forward)
    {
        float a = yaw * Mathf.Deg2Rad;
        return centre + P(Mathf.Cos(a), -Mathf.Sin(a)) * right + P(Mathf.Sin(a), Mathf.Cos(a)) * forward;
    }

    static void Road(string paint, float half, params Vector2[] points)
    {
        for (int s = 0; s + 1 < points.Length; s++) roads.Add((points[s], points[s + 1], half, paint));
    }

    /// <summary>Lines both sides of a street with buildings that face it.</summary>
    static void Street(Vector2 a, Vector2 b, float half, string paint, string prefix, int variants, float radius)
    {
        Road(paint, half, a, b);
        var along = (b - a).normalized;
        var side = Vector2.Perpendicular(along);
        float length = Vector2.Distance(a, b);
        foreach (int sign in new[] { -1, 1 })
            for (float t = radius; t < length; t += 3)
            {
                var at = a + along * t + side * (sign * (half + radius + .8f));
                var face = -side * sign;
                Try(prefix + random.Next(variants), at, Mathf.Atan2(face.x, face.y) * Mathf.Rad2Deg, radius);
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
            patches.Add((at, P(13, 11), "soil"));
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
            Spawn(key, at, a * Mathf.Rad2Deg, Ground(at));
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

    // Every pad is levelled here, before terrain is baked; the returned actions place the buildings.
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
        Level(summit, 26);
        var court = Site(P(2480, 660), 55, 35);
        var cliffs = Site(P(2850, 620), 35, 35);

        Vector2 Harbour(float x, float z, int seaward, float radius)
        {
            var shore = Coast(x, z, seaward);
            Level(shore - P(seaward * (radius * .8f + 8), 0), radius * .8f);
            return shore;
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
            patches.Add((city, P(38, 34), "paving"));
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
            patches.Add((council, P(24, 20), "paving"));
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
            patches.Add((estuary, P(22, 18), "paving"));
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
                    patches.Add((centre, P(20, 18), "paving"));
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
            patches.Add((capital, P(46, 46), "paving"));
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
                foreach (var z in new[] { -1, 1 }) Spawn("WatchTower", capital + P(x, z) * 104.6f, 0, Ground(capital + P(x, z) * 104.6f));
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
            patches.Add((crossroads, P(30, 28), "paving"));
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
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogStartDistance = 300;
        RenderSettings.fogEndDistance = 2600;
        RenderSettings.fogColor = new Color(.68f, .73f, .78f);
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
