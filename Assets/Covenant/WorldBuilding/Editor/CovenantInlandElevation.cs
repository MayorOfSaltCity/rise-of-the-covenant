using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Covenant.WorldBuilding
{
    /// <summary>Raises the existing regional landscape through the settlement refit, not a tile transform.</summary>
    internal static class CovenantInlandElevation
    {
        const int W = CovenantTerrainSource.Width, H = CovenantTerrainSource.Length;
        const float Cell = CovenantTerrainSource.Cell, Sea = CovenantTerrainSource.Sea;
        const float Lift = 24, CoastKeep = 100, CoastFull = 400, BankBlend = 150;
        const string ScenePath = "Assets/Scenes/GameWorld.unity";
        const string Folder = "Assets/World/InlandElevation";
        const string Original = Folder + "/original-regional.bytes";
        const string Expected = Folder + "/last-applied-regional.bytes";
        const string StatePath = Folder + "/state.json";
        static float[,] requested;

        [Serializable] sealed class State
        {
            public int version = 1;
            public bool completed;
            public float lift;
            public string backup;
        }

        [MenuItem("Covenant/World/Raise Inland Terrain (Preserve Coast)")]
        public static void Raise() => Apply(Lift);

        [MenuItem("Covenant/World/Restore Inland Elevation Baseline")]
        public static void Restore() => Apply(0);

        internal static void ApplyRequested(float[,] heights)
        {
            if (requested == null) return;
            if (heights.GetLength(0) != W || heights.GetLength(1) != H)
                throw new InvalidOperationException("Inland elevation grid dimensions do not match the regional terrain.");
            Array.Copy(requested, heights, requested.Length);
        }

        static Terrain[] SceneTerrains(out Transform world)
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath || scene.isDirty)
                throw new InvalidOperationException("Open GameWorld and save pending scene changes first.");
            world = scene.GetRootGameObjects().SingleOrDefault(g => g.name == "Trivium World")?.transform;
            if (!world || !world.Find("Terrain")) throw new InvalidOperationException("The authored world terrain is missing.");
            var tiles = world.Find("Terrain").GetComponentsInChildren<Terrain>(true);
            if (tiles.Length != 24 || tiles.Any(t => !t.terrainData || string.IsNullOrEmpty(AssetDatabase.GetAssetPath(t.terrainData))) ||
                tiles.Select(t => t.terrainData).Distinct().Count() != 24)
                throw new InvalidOperationException("Expected 24 independent, saved terrain tiles.");
            return tiles;
        }

        static string RegionalPath(int x, int z) => $"Assets/World/SettlementContours/regional_{x}_{z}.asset";
        static float[,] ReadRegional(Terrain[] tiles)
        {
            var grid = new float[W, H]; var seen = new bool[W, H]; var positions = new HashSet<Vector2Int>();
            foreach (var terrain in tiles)
            {
                int tx = Mathf.RoundToInt(terrain.transform.position.x / 512), tz = Mathf.RoundToInt(terrain.transform.position.z / 512);
                if (tx < 0 || tx >= 6 || tz < 0 || tz >= 4 || !positions.Add(new Vector2Int(tx, tz)) ||
                    (terrain.transform.position - new Vector3(tx * 512, 0, tz * 512)).sqrMagnitude > .01f)
                    throw new InvalidOperationException("Unexpected regional tile placement: " + terrain.name);
                var data = AssetDatabase.LoadAssetAtPath<TerrainData>(RegionalPath(tx, tz));
                if (!data) throw new InvalidOperationException("Run Refit Settlements to Landscape once to establish the regional baseline first.");
                int n = data.heightmapResolution, stride = (n - 1) / 256;
                if (stride < 1 || (n - 1) % 256 != 0 || (data.size - new Vector3(512, 180, 512)).sqrMagnitude > .01f)
                    throw new InvalidOperationException("Unexpected regional baseline dimensions: " + data.name);
                var h = data.GetHeights(0, 0, n, n);
                for (int z = 0; z <= 256; z++) for (int x = 0; x <= 256; x++)
                {
                    int gx = tx * 256 + x, gz = tz * 256 + z;
                    float value = h[z * stride, x * stride] * 180;
                    if (seen[gx, gz] && Mathf.Abs(grid[gx, gz] - value) > .02f)
                        throw new InvalidOperationException("Regional height seams disagree; retain the current world and repair the baseline first.");
                    grid[gx, gz] = value; seen[gx, gz] = true;
                }
            }
            return grid;
        }

        static void Apply(float lift)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play mode first.");
            CovenantPrefabLibraryAudit.RequireIdle();
            CovenantTerrainWeatherBinding.RequireShaders();
            var tiles = SceneTerrains(out var world);
            CovenantTerrainHeightBinding.Validate(tiles.ToList());
            var current = ReadRegional(tiles);
            bool hasBaseline = File.Exists(Original);
            if (lift == 0 && !hasBaseline) throw new InvalidOperationException("No inland elevation baseline has been captured.");
            if (hasBaseline)
            {
                var state = File.Exists(StatePath) ? JsonUtility.FromJson<State>(File.ReadAllText(StatePath)) : null;
                if (state == null || state.version != 1 || !state.completed || !File.Exists(Expected))
                    throw new InvalidOperationException("The previous inland pass was interrupted. Restore its scene, Terrain and regional baselines from the backup recorded in " + StatePath + " before retrying.");
                var expected = ReadGrid(Expected);
                for (int z = 0; z < H; z++) for (int x = 0; x < W; x++)
                    if (Mathf.Abs(current[x, z] - expected[x, z]) > .02f)
                        throw new InvalidOperationException("Regional elevations changed after the last inland pass. Refusing to overwrite the newer geography with the captured baseline.");
            }
            var original = hasBaseline ? ReadGrid(Original) : current;
            var plan = Plan(original, world, lift);
            float maxChange = 0; int changed = 0;
            for (int z = 0; z < H; z++) for (int x = 0; x < W; x++)
            {
                float delta = Mathf.Abs(plan[x, z] - current[x, z]);
                maxChange = Mathf.Max(maxChange, delta); if (delta > .02f) changed++;
            }
            if (maxChange <= .02f) { Debug.Log("Inland elevations already match this pass; no terrain was changed."); return; }
            string description = lift > 0 ?
                "Raise inland lowlands by up to 24 m, tapering across a 100–400 m coastal band and broad riverbanks. Shoreline, river water and the authored crater stay fixed." :
                "Restore the captured regional elevations and refit the settlements to them.";
            if (!EditorUtility.DisplayDialog("Inland elevation", description +
                $"\n\n{changed:N0} regional samples change; maximum change {maxChange:F2} m. Buildings retain their horizontal positions; vertical placement, roads, foundations, vegetation and weather bindings are refreshed. Scene and terrain recovery copies will be saved to Logs/InlandElevation.",
                lift > 0 ? "Raise and refit" : "Restore and refit", "Cancel")) return;
            AssetDatabase.SaveAssets();
            string backup = Backup(tiles);
            Directory.CreateDirectory(Folder);
            if (!hasBaseline) WriteGrid(Original, original);
            var pending = new State { completed = false, lift = lift, backup = backup };
            File.WriteAllText(StatePath, JsonUtility.ToJson(pending, true));
            try
            {
                requested = plan;
                CovenantWorldAssembly.RefitSettlements();
                var completedTiles = SceneTerrains(out _);
                WriteGrid(Expected, ReadRegional(completedTiles));
                pending.completed = true;
                File.WriteAllText(StatePath, JsonUtility.ToJson(pending, true));
                AssetDatabase.Refresh();
                Debug.Log($"COVENANT_INLAND_ELEVATION_APPLIED lift={lift:F1}m maxChange={maxChange:F2}m backup={backup}. Coast and water levels preserved.");
            }
            catch
            {
                Debug.LogError("Inland elevation did not complete. Retain the recovery copy at " + backup + ". Restore the saved scene, Terrain, regional baselines and inland state before retrying.");
                throw;
            }
            finally { requested = null; EditorUtility.ClearProgressBar(); }
        }

        static float Smooth(float a, float b, float value) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, value));
        static float[,] Plan(float[,] original, Transform world, float lift)
        {
            var result = (float[,])original.Clone();
            if (lift == 0) return result;
            var coast = CoastDistance(original);
            var bank = BankProtection(world);
            for (int z = 0; z < H; z++) for (int x = 0; x < W; x++)
            {
                float h = original[x, z];
                float dry = Smooth(Sea + .75f, Sea + 4, h);
                float inland = Smooth(CoastKeep, CoastFull, coast[x, z]);
                float lowland = 1 - Smooth(60, 110, h);
                float crater = Smooth(160, 230, Vector2.Distance(new Vector2(x * Cell, z * Cell), new Vector2(600, 1624)));
                result[x, z] = h + lift * dry * inland * lowland * crater * (1 - bank[x, z]);
            }
            return result;
        }

        static float[,] CoastDistance(float[,] heights)
        {
            // Only boundary-connected ocean establishes the coastline; river surfaces are handled separately.
            var ocean = new bool[W, H]; var queue = new int[W * H]; int head = 0, tail = 0;
            void Seed(int x, int z)
            {
                if (x < 0 || z < 0 || x >= W || z >= H || ocean[x, z] || heights[x, z] > Sea) return;
                ocean[x, z] = true; queue[tail++] = z * W + x;
            }
            for (int x = 0; x < W; x++) { Seed(x, 0); Seed(x, H - 1); }
            for (int z = 0; z < H; z++) { Seed(0, z); Seed(W - 1, z); }
            while (head < tail)
            {
                int k = queue[head++], x = k % W, z = k / W;
                Seed(x - 1, z); Seed(x + 1, z); Seed(x, z - 1); Seed(x, z + 1);
            }
            if (tail == 0) throw new InvalidOperationException("No boundary-connected ocean found; coast preservation cannot be established.");
            var distance = new float[W, H];
            // Separable squared Euclidean distance preserves the coast in world metres,
            // independent of diagonal shoreline orientation or terrain tile boundaries.
            var input = new double[W]; var output = new double[W];
            var sites = new int[W]; var edges = new double[W + 1];
            for (int z = 0; z < H; z++)
            {
                for (int x = 0; x < W; x++) input[x] = ocean[x, z] ? 0 : 1e12;
                DistanceLine(input, output, W, sites, edges);
                for (int x = 0; x < W; x++) distance[x, z] = (float)output[x];
            }
            for (int x = 0; x < W; x++)
            {
                for (int z = 0; z < H; z++) input[z] = distance[x, z];
                DistanceLine(input, output, H, sites, edges);
                for (int z = 0; z < H; z++) distance[x, z] = (float)Math.Sqrt(output[z]) * Cell;
            }
            return distance;
        }

        static void DistanceLine(double[] input, double[] output, int count, int[] sites, double[] edges)
        {
            int last = 0; sites[0] = 0;
            edges[0] = double.NegativeInfinity; edges[1] = double.PositiveInfinity;
            for (int q = 1; q < count; q++)
            {
                double boundary;
                while (true)
                {
                    int p = sites[last];
                    boundary = ((input[q] + (double)q * q) - (input[p] + (double)p * p)) / (2 * (q - p));
                    if (boundary > edges[last]) break;
                    last--;
                }
                sites[++last] = q; edges[last] = boundary; edges[last + 1] = double.PositiveInfinity;
            }
            last = 0;
            for (int q = 0; q < count; q++)
            {
                while (edges[last + 1] < q) last++;
                double delta = q - sites[last]; output[q] = delta * delta + input[sites[last]];
            }
        }

        static float[,] BankProtection(Transform world)
        {
            var mask = new float[W, H];
            void Protect(Vector2 a, Vector2 b, float halfA, float halfB, float blend)
            {
                float reach = Mathf.Max(halfA, halfB) + blend;
                int x0 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.x, b.x) - reach) / Cell));
                int x1 = Mathf.Min(W - 1, Mathf.CeilToInt((Mathf.Max(a.x, b.x) + reach) / Cell));
                int z0 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.y, b.y) - reach) / Cell));
                int z1 = Mathf.Min(H - 1, Mathf.CeilToInt((Mathf.Max(a.y, b.y) + reach) / Cell));
                var ab = b - a; float length = Mathf.Max(ab.sqrMagnitude, .0001f);
                for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++)
                {
                    var p = new Vector2(x * Cell, z * Cell);
                    float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / length);
                    float width = Mathf.Lerp(halfA, halfB, t), d = Vector2.Distance(p, a + ab * t);
                    mask[x, z] = Mathf.Max(mask[x, z], 1 - Smooth(width, width + blend, d));
                }
            }
            void ProtectStructure(Transform structure, float minimum)
            {
                var renderers = structure.GetComponentsInChildren<Renderer>(true).Where(r => !(r is ParticleSystemRenderer)).ToArray();
                var centre = structure.position; float radius = minimum;
                if (renderers.Length > 0)
                {
                    var bounds = renderers[0].bounds;
                    foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
                    centre = bounds.center;
                    radius = Mathf.Max(radius, new Vector2(bounds.extents.x, bounds.extents.z).magnitude + 8);
                }
                var p = new Vector2(centre.x, centre.z); Protect(p, p, radius, radius, 110);
            }
            var river = world.Find("River"); var filter = river ? river.GetComponent<MeshFilter>() : null;
            if (!filter || !filter.sharedMesh || !filter.sharedMesh.isReadable)
                throw new InvalidOperationException("Readable authored river surface required to protect the channel.");
            var vertices = filter.sharedMesh.vertices;
            if (vertices.Length < 4 || vertices.Length % 2 != 0) throw new InvalidOperationException("Unexpected river strip layout.");
            Vector2 previous = default; float previousHalf = 0;
            for (int i = 0; i < vertices.Length; i += 2)
            {
                var a = river.TransformPoint(vertices[i]); var b = river.TransformPoint(vertices[i + 1]);
                var centre = new Vector2((a.x + b.x) * .5f, (a.z + b.z) * .5f);
                float half = Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z)) * .5f + 8;
                Protect(centre, centre, half, half, BankBlend);
                if (i > 0 && Vector2.Distance(previous, centre) <= 40) Protect(previous, centre, previousHalf, half, BankBlend);
                previous = centre; previousHalf = half;
            }
            var crossings = world.Find("River crossings");
            if (crossings) foreach (Transform bridge in crossings) ProtectStructure(bridge, 28);
            foreach (Transform civ in world)
            {
                if (!civ.name.StartsWith("C0", StringComparison.Ordinal)) continue;
                foreach (Transform town in civ) foreach (Transform child in town)
                    if (CovenantStructureGeometry.TryGetBuildingKey(child, out var key) &&
                        (key == "Pier" || key == "WaterMill" || key == "Bridge" || key == "Ship"))
                        ProtectStructure(child, 18);
            }
            return mask;
        }

        static float[,] ReadGrid(string path)
        {
            if (new FileInfo(path).Length != (long)W * H * sizeof(float)) throw new InvalidDataException("Invalid inland baseline size: " + path);
            var grid = new float[W, H];
            using (var reader = new BinaryReader(File.OpenRead(path)))
                for (int z = 0; z < H; z++) for (int x = 0; x < W; x++)
                {
                    float value = reader.ReadSingle();
                    if (float.IsNaN(value) || float.IsInfinity(value) || value < 0 || value > 180) throw new InvalidDataException("Invalid inland baseline height.");
                    grid[x, z] = value;
                }
            return grid;
        }
        static void WriteGrid(string path, float[,] grid)
        {
            using (var writer = new BinaryWriter(File.Create(path)))
                for (int z = 0; z < H; z++) for (int x = 0; x < W; x++) writer.Write(grid[x, z]);
        }
        static string Backup(Terrain[] tiles)
        {
            string backup = "Logs/InlandElevation/" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmssfff");
            void Copy(string path)
            {
                if (!File.Exists(path)) return;
                string target = Path.Combine(backup, path); Directory.CreateDirectory(Path.GetDirectoryName(target)); File.Copy(path, target, false);
            }
            void FolderCopy(string folder)
            {
                if (Directory.Exists(folder)) foreach (var file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories)) Copy(file);
            }
            Copy(ScenePath);
            foreach (var tile in tiles) Copy(AssetDatabase.GetAssetPath(tile.terrainData));
            FolderCopy("Assets/World/SettlementContours");
            FolderCopy("Assets/World/Generated/TerrainDepressions");
            FolderCopy("Assets/World/Generated/TerrainWeatherMaterials");
            FolderCopy(Folder);
            return backup;
        }
    }
}
