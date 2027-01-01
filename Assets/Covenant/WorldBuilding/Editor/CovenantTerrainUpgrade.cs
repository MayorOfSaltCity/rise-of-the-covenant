using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Single canonical R16 source; rows run south to north, shared samples are exact.</summary>
public static class CovenantTerrainSource
{
    public const int TilesX = 6, TilesZ = 4, TileRes = 257, Width = 1537, Length = 1025;
    public const float Cell = 2f, TileSize = 512f, Height = 180f, Sea = 18f;
    public static float[,] Read()
    {
        var heights = new float[Length, Width];
        var seen = new bool[Length, Width];
        for (int tz = 0; tz < TilesZ; tz++)
        for (int tx = 0; tx < TilesX; tx++)
        {
            string path = $"Assets/World/Heightmaps/tile_{tx}_{tz}.r16";
            var bytes = File.ReadAllBytes(path);
            if (bytes.Length != TileRes * TileRes * 2) throw new InvalidDataException(path + ": incorrect R16 dimensions.");
            for (int j = 0; j < TileRes; j++)
            for (int i = 0; i < TileRes; i++)
            {
                int p = (j * TileRes + i) * 2, z = tz * 256 + j, x = tx * 256 + i;
                float h = (bytes[p] | bytes[p + 1] << 8) / 65535f;
                if (seen[z, x] && heights[z, x] != h) throw new InvalidDataException(path + ": tile seam mismatch.");
                heights[z, x] = h;
                seen[z, x] = true;
            }
        }
        return heights;
    }
}

/// <summary>Update existing TerrainData in place. Do not run the destructive world assembler for an existing populated world.</summary>
public static class CovenantTerrainUpgrade
{
    const string ScenePath = "Assets/Scenes/GameWorld.unity";
    const int W = CovenantTerrainSource.Width, H = CovenantTerrainSource.Length, R = CovenantTerrainSource.TileRes;
    const float Cell = CovenantTerrainSource.Cell, Tile = CovenantTerrainSource.TileSize, MaxHeight = CovenantTerrainSource.Height, Sea = CovenantTerrainSource.Sea;
    static readonly string[] Layers = { "grass", "sand", "rock", "ash", "soil", "dirt", "paving" };

    [MenuItem("Covenant/World/Apply Revised Terrain (Keep Settlements)")]
    public static void Apply()
    {
        CovenantPrefabLibraryAudit.RequireIdle();
        var scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath)
            throw new InvalidOperationException("Open GameWorld.unity before applying revised terrain.");
        if (scene.isDirty)
            throw new InvalidOperationException("Save existing scene changes before applying revised terrain.");
        var root = scene.GetRootGameObjects().SingleOrDefault(g => g.name == "Trivium World");
        if (root == null) throw new InvalidOperationException("Existing Trivium World not found.");
        var lands = root.transform.Find("Terrain");
        if (lands == null) throw new InvalidOperationException("Terrain hierarchy not found.");
        var tiles = new Terrain[CovenantTerrainSource.TilesZ, CovenantTerrainSource.TilesX];
        var old = new float[H, W];
        var fresh = CovenantTerrainSource.Read();  // All tiles and seams validated before writing.
        foreach (var t in lands.GetComponentsInChildren<Terrain>(true))
        {
            var d = t.terrainData;
            int x = Mathf.RoundToInt(t.transform.position.x / Tile), z = Mathf.RoundToInt(t.transform.position.z / Tile);
            if (x < 0 || x >= CovenantTerrainSource.TilesX || z < 0 || z >= CovenantTerrainSource.TilesZ ||
                tiles[z, x] != null || d == null || d.heightmapResolution != R ||
                (d.size - new Vector3(Tile, MaxHeight, Tile)).sqrMagnitude > .01f ||
                (t.transform.position - new Vector3(x * Tile, 0, z * Tile)).sqrMagnitude > .01f)
                throw new InvalidOperationException("Unexpected terrain layout: " + t.name);
            if ((d.terrainLayers.Length != Layers.Length && (d.terrainLayers.Length != Layers.Length+1 || d.terrainLayers.Count(l=>l!=null&&l.name=="forest_grass")!=1)) || !Layers.All(name => d.terrainLayers.Count(l => l != null && l.name == name) == 1))
                throw new InvalidOperationException("Unexpected terrain paint layer configuration: " + t.name);
            if (string.IsNullOrEmpty(AssetDatabase.GetAssetPath(d)))
                throw new InvalidOperationException("Terrain data is not saved as an asset: " + t.name);
            tiles[z, x] = t;
            var h = d.GetHeights(0, 0, R, R);
            for (int j = 0; j < R; j++) for (int i = 0; i < R; i++) old[z * 256 + j, x * 256 + i] = h[j, i];
        }
        for (int z = 0; z < CovenantTerrainSource.TilesZ; z++)
        for (int x = 0; x < CovenantTerrainSource.TilesX; x++)
            if (tiles[z, x] == null) throw new InvalidOperationException($"Missing Terrain_{x}_{z}");

        // Protect existing constructed footprints, roads, fields, river water/bridges and character spawn surfaces.
        var distance = new int[H, W];
        for (int j = 0; j < H; j++) for (int i = 0; i < W; i++) distance[j, i] = 100000;
        void MarkRect(float x0, float z0, float x1, float z1)
        {
            if (x1 < 0 || z1 < 0 || x0 > (W - 1) * Cell || z0 > (H - 1) * Cell) return;
            int i0 = Mathf.Clamp(Mathf.FloorToInt(x0 / Cell), 0, W - 1), i1 = Mathf.Clamp(Mathf.CeilToInt(x1 / Cell), 0, W - 1);
            int j0 = Mathf.Clamp(Mathf.FloorToInt(z0 / Cell), 0, H - 1), j1 = Mathf.Clamp(Mathf.CeilToInt(z1 / Cell), 0, H - 1);
            for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++) distance[j, i] = 0;
        }
        foreach (Transform region in root.transform)
        {
            if (!region.name.StartsWith("C0", StringComparison.Ordinal) && region.name != "River crossings") continue;
            foreach (var r in region.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer) continue;
                var b = r.bounds;
                MarkRect(b.min.x - 2, b.min.z - 2, b.max.x + 2, b.max.z + 2);
            }
        }
        var channel = root.transform.Find("River");
        var riverMesh = channel == null ? null : channel.GetComponent<MeshFilter>();
        if (riverMesh == null || riverMesh.sharedMesh == null)
            throw new InvalidOperationException("Existing river surface missing; refusing to overwrite terrain.");
        var verts = riverMesh.sharedMesh.vertices;
        for (int i = 0; i + 1 < verts.Length; i += 2)
        {
            Vector3 a = channel.TransformPoint(verts[i]), b = channel.TransformPoint(verts[i + 1]);
            MarkRect(Mathf.Min(a.x, b.x) - 18, Mathf.Min(a.z, b.z) - 18,
                     Mathf.Max(a.x, b.x) + 18, Mathf.Max(a.z, b.z) + 18);
        }
        foreach (var personRoot in scene.GetRootGameObjects().Where(g => g.name == "Trivium People"))
        {
            foreach (var character in personRoot.GetComponentsInChildren<CharacterController>(true))
            {
                var p = character.transform.position;
                MarkRect(p.x - 4, p.z - 4, p.x + 4, p.z + 4);
            }
            foreach (var agent in personRoot.GetComponentsInChildren<UnityEngine.AI.NavMeshAgent>(true))
            {
                var p = agent.transform.position;
                MarkRect(p.x - 4, p.z - 4, p.x + 4, p.z + 4);
            }
        }
        foreach (var t in tiles)
        {
            var d = t.terrainData;
            int[] reserved = d.terrainLayers.Select((l, i) => (name: l.name, index: i))
                .Where(p => p.name == "soil" || p.name == "dirt" || p.name == "paving").Select(p => p.index).ToArray();
            var a = d.GetAlphamaps(0, 0, d.alphamapWidth, d.alphamapHeight);
            for (int j = 0; j < d.alphamapHeight; j++)
            for (int i = 0; i < d.alphamapWidth; i++)
            {
                float sum = 0;
                foreach (int k in reserved) sum += a[j, i, k];
                if (sum < .20f) continue;
                float x = t.transform.position.x + (i + .5f) / d.alphamapWidth * Tile;
                float z = t.transform.position.z + (j + .5f) / d.alphamapHeight * Tile;
                MarkRect(x - 2, z - 2, x + 2, z + 2);
            }
        }
        // Chamfer distance in approximately metres; preserve old grades at constructed surfaces and blend in the new DEM.
        for (int j = 0; j < H; j++) for (int i = 0; i < W; i++)
        {
            int v = distance[j, i];
            if (i > 0) v = Mathf.Min(v, distance[j, i - 1] + 2);
            if (j > 0)
            {
                v = Mathf.Min(v, distance[j - 1, i] + 2);
                if (i > 0) v = Mathf.Min(v, distance[j - 1, i - 1] + 3);
                if (i + 1 < W) v = Mathf.Min(v, distance[j - 1, i + 1] + 3);
            }
            distance[j, i] = v;
        }
        for (int j = H - 1; j >= 0; j--) for (int i = W - 1; i >= 0; i--)
        {
            int v = distance[j, i];
            if (i + 1 < W) v = Mathf.Min(v, distance[j, i + 1] + 2);
            if (j + 1 < H)
            {
                v = Mathf.Min(v, distance[j + 1, i] + 2);
                if (i > 0) v = Mathf.Min(v, distance[j + 1, i - 1] + 3);
                if (i + 1 < W) v = Mathf.Min(v, distance[j + 1, i + 1] + 3);
            }
            distance[j, i] = v;
            float blend = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(6, 46, v));
            fresh[j, i] = Mathf.Lerp(old[j, i], fresh[j, i], blend);
        }
        if (!Application.isBatchMode && !EditorUtility.DisplayDialog("Apply revised terrain",
            "Updates 24 existing TerrainData assets and natural paint, retains constructed ground and all scene objects. Original terrain files will be backed up to Logs/TerrainUpgrade. Continue?", "Apply", "Cancel")) return;
        var backup = Path.Combine("Logs", "TerrainUpgrade", DateTime.UtcNow.ToString("yyyyMMdd-HHmmssfff"));
        Directory.CreateDirectory(backup);
        AssetDatabase.SaveAssets();
        foreach (var t in tiles)
        {
            string path = AssetDatabase.GetAssetPath(t.terrainData);
            File.Copy(path, Path.Combine(backup, Path.GetFileName(path)), false);
        }
        try
        {
            for (int z = 0; z < CovenantTerrainSource.TilesZ; z++)
            for (int x = 0; x < CovenantTerrainSource.TilesX; x++)
            {
                var terrain = tiles[z, x];
                var d = terrain.terrainData;
                var h = new float[R, R];
                for (int j = 0; j < R; j++) for (int i = 0; i < R; i++) h[j, i] = fresh[z * 256 + j, x * 256 + i];
                d.SetHeights(0, 0, h);
                PaintNatural(d, terrain.transform.position);
                // Retain existing tree prototypes, re-snap valid trees, discard newly submerged trees.
                var keep = d.treeInstances.Where(tree => d.GetInterpolatedHeight(tree.position.x, tree.position.z) > Sea + 1f &&
                    d.GetSteepness(tree.position.x, tree.position.z) <= 43f).ToArray();
                d.SetTreeInstances(keep, true);
                EditorUtility.SetDirty(d);
                terrain.Flush();
            }
            AssetDatabase.SaveAssets();
            Debug.Log("COVENANT_REVISED_TERRAIN_APPLIED: 24 tiles; backup: " + backup +
                "; settlements/roads/river preserved. Re-bake surface bounce and regenerate forests if required.");
        }
        catch
        {
            Debug.LogError("Terrain upgrade failed. Restore original TerrainData files from " + backup + " with Unity closed.");
            throw;
        }
    }

    static void PaintNatural(TerrainData d, Vector3 origin)
    {
        int n = d.alphamapWidth, m = d.alphamapHeight;
        var alpha = d.GetAlphamaps(0, 0, n, m);
        int grass = Array.FindIndex(d.terrainLayers, l => l.name == "grass"), sand = Array.FindIndex(d.terrainLayers, l => l.name == "sand"),
            rock = Array.FindIndex(d.terrainLayers, l => l.name == "rock"), ash = Array.FindIndex(d.terrainLayers, l => l.name == "ash");
        for (int j = 0; j < m; j++) for (int i = 0; i < n; i++)
        {
            float u = (i + .5f) / n, v = (j + .5f) / m;
            float h = d.GetInterpolatedHeight(u, v), slope = d.GetSteepness(u, v), x = origin.x + u * Tile, z = origin.z + v * Tile,
                noise = Mathf.PerlinNoise(x * .03f, z * .03f) - .5f;
            float rest = Mathf.Clamp01(alpha[j, i, grass] + alpha[j, i, sand] + alpha[j, i, rock] + alpha[j, i, ash]);
            float s = 1 - Mathf.InverseLerp(Sea + 1.5f, Sea + 5f, h + noise * 3f);
            float r = Mathf.Max(Mathf.InverseLerp(17, 33, slope + noise * 10), Mathf.InverseLerp(95, 120, h + noise * 20));
            float a = Mathf.InverseLerp(1180, 1420, z + noise * 200) * (1 - Mathf.InverseLerp(1650, 1850, x));
            alpha[j, i, sand] = rest * s;
            alpha[j, i, rock] = rest * r * (1 - s);
            alpha[j, i, ash] = rest * a * (1 - s) * (1 - r);
            alpha[j, i, grass] = Mathf.Max(0, rest - alpha[j, i, sand] - alpha[j, i, rock] - alpha[j, i, ash]);
        }
        d.SetAlphamaps(0, 0, alpha);
    }
}
