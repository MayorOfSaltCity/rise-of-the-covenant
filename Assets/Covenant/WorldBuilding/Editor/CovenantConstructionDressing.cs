using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Random = System.Random;

/// <summary>Additive construction contact geometry and alley storage for the existing world.</summary>
internal static class CovenantConstructionDressing
{
    const string RootName = "Construction dressing (generated)";
    const string StagingName = "Construction dressing (staging)";
    const string AssetsRoot = "Assets/World/Generated/ConstructionDressing";
    const string PropsPath = "Assets/Medieval Props Pack 01/Universal Render Pipeline(URP)/Prefabs/";
    const float ClearPassage = 1.8f;
    static readonly string[] PropNames = { "Barrel 01", "Crate_01", "Wooden Box 01" };

    sealed class Wall
    {
        internal Transform owner;
        internal Vector3 a, b, outward;
        internal bool stairs;
    }

    sealed class Context
    {
        internal Terrain[] terrains;
        internal HashSet<Collider> obstacles;
        internal readonly Dictionary<Collider, Transform> buildingObstacles = new Dictionary<Collider, Transform>();
        internal CovenantSettlementTerrain.Street[] streets;
        internal readonly List<CovenantStructureGeometry.Entrance> entrances = new List<CovenantStructureGeometry.Entrance>();
        internal readonly List<Bounds> placed = new List<Bounds>();
        internal readonly Dictionary<Transform, int> storageCounts = new Dictionary<Transform, int>();
        internal readonly Dictionary<(int, int, TerrainLayer), CovenantContourLayout.Geometry> meshes =
            new Dictionary<(int, int, TerrainLayer), CovenantContourLayout.Geometry>();
        internal readonly Dictionary<TerrainLayer, Material> materials = new Dictionary<TerrainLayer, Material>();
        internal string folder;
        internal Transform root, props;
        internal int heaps, propCount;

        internal bool Ground(Vector3 p, out float y, out Terrain tile)
        {
            foreach (var t in terrains)
            {
                var o = t.transform.position; var s = t.terrainData.size;
                if (p.x < o.x || p.z < o.z || p.x >= o.x + s.x || p.z >= o.z + s.z) continue;
                float u = (p.x - o.x) / s.x, v = (p.z - o.z) / s.z;
                y = t.SampleHeight(p) + o.y; tile = t;
                return y > 18.75f && t.terrainData.GetSteepness(u, v) < 34f;
            }
            y = 0; tile = null; return false;
        }

        internal bool Access(Vector3 p, float radius, bool stairContact = false)
        {
            var q = new Vector2(p.x, p.z);
            foreach (var street in streets)
                if (Distance(q, street.a, street.b) < street.half + radius + (stairContact ? 0 : .15f)) return false;
            foreach (var entrance in entrances)
            {
                var d = p - entrance.threshold; d.y = 0;
                float along = Vector3.Dot(d, entrance.forward);
                Ground(entrance.threshold, out float y, out _);
                float approach = Mathf.Max(3f, (entrance.threshold.y - y) / .18f * .30f + 2f);
                if (along > -1f - radius && along < approach + radius &&
                    Mathf.Abs(Vector3.Dot(d, Vector3.Cross(Vector3.up, entrance.forward))) < entrance.width * .5f + radius + (stairContact ? 0 : .2f))
                    return false;
            }
            return true;
        }

        internal bool Blocked(Bounds bounds, Transform owner, bool earth, Vector3 contact = default, Vector3 outward = default)
        {
            foreach (var c in Physics.OverlapBox(bounds.center, bounds.extents, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
            {
                if (!obstacles.Contains(c)) continue;
                if (earth && (c.transform == owner || c.transform.IsChildOf(owner))) continue;
                if (earth)
                {
                    // The building and its support can have separate colliders. Permit
                    // only their matching contact face, not an unrelated obstacle.
                    var start = contact + outward * .35f; start.y = bounds.center.y;
                    if (c.Raycast(new Ray(start, -outward), out var hit, .6f) &&
                        Vector3.Dot(hit.normal, outward) > .95f && Mathf.Abs(Vector3.Dot(hit.point - contact, outward)) < .12f)
                        continue;
                }
                return true;
            }
            return placed.Any(b => b.Intersects(bounds));
        }

        internal float AlleyGap(Vector3 at, Vector3 normal, Transform owner)
        {
            if (!Ground(at + normal * .15f, out float y, out _)) return 0;
            var ray = new Ray(new Vector3(at.x, y + .8f, at.z) + normal * .15f, normal);
            float gap = float.PositiveInfinity;
            foreach (var pair in buildingObstacles)
            {
                var collider = pair.Key;
                if (!collider.bounds.IntersectRay(ray, out float distance) || distance > 9f) continue;
                if (pair.Value == owner)
                {
                    // An inner wall must not cast through its own building into an alley.
                    if (collider.Raycast(ray, out _, 9f)) return 0;
                    continue;
                }
                if (collider.Raycast(ray, out var hit, 9f)) gap = Mathf.Min(gap, hit.distance + .15f);
            }
            return gap;
        }

        internal TerrainLayer Surface(Terrain tile, Vector3 p, bool rock)
        {
            var data = tile.terrainData; var o = tile.transform.position;
            int x = Mathf.Clamp((int)((p.x - o.x) / data.size.x * data.alphamapWidth), 0, data.alphamapWidth - 1);
            int z = Mathf.Clamp((int)((p.z - o.z) / data.size.z * data.alphamapHeight), 0, data.alphamapHeight - 1);
            var weights = data.GetAlphamaps(x, z, 1, 1); var layers = data.terrainLayers;
            if (rock)
            {
                var stone = layers.FirstOrDefault(l => l != null && l.name == "rock" && l.diffuseTexture != null);
                if (stone != null) return stone;
            }
            TerrainLayer chosen = null; float best = -1;
            for (int i = 0; i < layers.Length; i++)
            {
                var l = layers[i];
                if (l == null || !(l.name == "sand" || l.name == "rock" || l.name == "soil" || l.name == "dirt" || l.name == "ash")) continue;
                if (weights[0, 0, i] > best) { best = weights[0, 0, i]; chosen = l; }
            }
            if (best < .05f)
                chosen = layers.FirstOrDefault(l => l != null && l.name == "soil" && l.diffuseTexture != null) ?? chosen;
            if (chosen == null || chosen.diffuseTexture == null)
                throw new InvalidOperationException("Missing local earth/rock terrain layer on " + tile.name);
            return chosen;
        }
    }

    [MenuItem("Covenant/World/Add Realistic Construction Geometry")]
    internal static void Apply()
    {
        CovenantPrefabLibraryAudit.RequireIdle();
        var scene = SceneManager.GetActiveScene();
        if (scene.path != "Assets/Scenes/GameWorld.unity") throw new InvalidOperationException("Open GameWorld first.");
        var world = scene.GetRootGameObjects().Single(g => g.name == "Trivium World").transform;
        if (world.Find(StagingName) != null) throw new InvalidOperationException("Inspect the existing construction staging root first.");
        if (!CovenantSettlementTerrain.TryReadPaintNetwork(out var streets))
            throw new InvalidOperationException("Construction dressing requires the existing saved street network.");
        var prefabs = PropNames.Select(n => AssetDatabase.LoadAssetAtPath<GameObject>(PropsPath + n + ".prefab")).ToArray();
        if (prefabs.Any(p => p == null)) throw new InvalidOperationException("Missing imported barrel or box prefab.");
        if (Shader.Find("Standard") == null) throw new InvalidOperationException("Built-in Standard shader is required.");
        var old = world.Find(RootName);
        var context = new Context { terrains = world.GetComponentsInChildren<Terrain>(true).Where(t => t.terrainData != null).ToArray(), streets = streets };
        if (context.terrains.Length == 0) throw new InvalidOperationException("No existing world terrain found.");
        Physics.SyncTransforms();
        context.obstacles = new HashSet<Collider>(world.GetComponentsInChildren<Collider>(true).Where(c => c.enabled && c.gameObject.activeInHierarchy &&
            !c.isTrigger && !(c is TerrainCollider) && (old == null || !c.transform.IsChildOf(old))));
        var buildings = new List<Transform>();
        foreach (Transform civ in world)
        {
            if (!civ.name.StartsWith("C0", StringComparison.Ordinal)) continue;
            foreach (Transform site in civ)
            foreach (Transform building in site)
                if (CovenantStructureGeometry.TryGetBuildingKey(building, out string key) &&
                    key != "Field" && key != "Ship" && key != "Pier" && key != "Bridge" && key != "WaterMill" && key != "GateArch")
                {
                    buildings.Add(building);
                    context.entrances.AddRange(CovenantStructureGeometry.Entrances(building));
                }
        }
        if (buildings.Count == 0) throw new InvalidOperationException("No authored settlement buildings found.");
        foreach (var building in buildings)
            foreach (var collider in building.GetComponentsInChildren<Collider>(true))
                if (context.obstacles.Contains(collider)) context.buildingObstacles[collider] = building;
        EnsureFolder(AssetsRoot);
        EnsureFolder("Assets/World/DressingMaterials");
        context.folder = AssetDatabase.GenerateUniqueAssetPath(AssetsRoot + "/Pass_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmssfff"));
        EnsureFolder(context.folder);
        context.root = new GameObject(StagingName).transform;
        context.root.SetParent(world, false);
        // World-space procedural geometry is authored relative to the identity root.
        context.root.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        context.root.localScale = new Vector3(1f / world.lossyScale.x, 1f / world.lossyScale.y, 1f / world.lossyScale.z);
        context.props = new GameObject("Alley storage").transform; context.props.SetParent(context.root, false);
        try
        {
            var walls = new List<Wall>();
            foreach (var building in buildings)
            foreach (var filter in building.GetComponentsInChildren<MeshFilter>(true))
                if (CovenantStructureGeometry.TryGetAuthoredMesh(filter, out var mesh))
                    walls.AddRange(Walls(filter, mesh, building, false, true));
            var works = world.Find("Contour settlement works");
            if (works != null)
                foreach (var filter in works.GetComponentsInChildren<MeshFilter>(true))
                    if (filter.sharedMesh != null && (filter.name.StartsWith("Stone_stairs_", StringComparison.Ordinal) ||
                        filter.name.StartsWith("Foundation_", StringComparison.Ordinal)))
                        walls.AddRange(Walls(filter, filter.sharedMesh, filter.transform,
                            filter.name.StartsWith("Stone_stairs_", StringComparison.Ordinal), false));
            walls = MergeWalls(walls).ToList();
            // Construction side faces come first, especially the stair/foundation junctions.
            var rng = new Random(721903);
            int processed = 0;
            foreach (var wall in walls.OrderByDescending(w => w.stairs).ThenBy(w => buildings.Contains(w.owner)))
            {
                if (processed++ % 32 == 0 && EditorUtility.DisplayCancelableProgressBar("Construction geometry", "Building earth and rock contacts", processed / (float)Mathf.Max(1, walls.Count) * .65f))
                    throw new OperationCanceledException("Construction pass canceled; previous dressing retained.");
                DressWall(context, wall, rng);
            }
            BakeEarth(context);
            processed = 0;
            foreach (var wall in walls.Where(w => buildings.Contains(w.owner)))
            {
                if (processed++ % 32 == 0 && EditorUtility.DisplayCancelableProgressBar("Construction geometry", "Placing alley storage", .65f + processed / (float)Mathf.Max(1, walls.Count) * .35f))
                    throw new OperationCanceledException("Construction pass canceled; previous dressing retained.");
                DressAlley(context, wall, prefabs, rng);
            }
            if (context.heaps == 0 || context.propCount == 0)
                throw new InvalidOperationException($"No complete construction pass could be placed safely ({context.heaps} earth patches, {context.propCount} props). Previous dressing retained.");
        }
        catch
        {
            UnityEngine.Object.DestroyImmediate(context.root.gameObject);
            AssetDatabase.DeleteAsset(context.folder);
            throw;
        }
        finally { EditorUtility.ClearProgressBar(); }
        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Add realistic construction geometry");
        int undo = Undo.GetCurrentGroup();
        Undo.RegisterCreatedObjectUndo(context.root.gameObject, "Create construction dressing");
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
        context.root.name = RootName;
        Undo.CollapseUndoOperations(undo);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = context.root.gameObject;
        Debug.Log($"Construction dressing: {context.heaps} earth/rock patches and {context.propCount} alley barrels/boxes. Save GameWorld to retain this pass.");
    }

    static IEnumerable<Wall> Walls(MeshFilter filter, Mesh mesh, Transform owner, bool stairs, bool lowOnly)
    {
        if (!mesh.isReadable) throw new InvalidOperationException("Construction source mesh is unreadable: " + filter.name);
        var vertices = mesh.vertices;
        for (int sub = 0; sub < mesh.subMeshCount; sub++)
        {
            var indices = mesh.GetTriangles(sub);
            if (lowOnly)
            {
                // Finalized buildings include clipped polygons and stitched triangle fans.
                // Read their horizontal low edges instead of assuming intact box quads.
                for (int i = 0; i + 2 < indices.Length; i += 3)
                {
                    var p = new[] { vertices[indices[i]], vertices[indices[i + 1]], vertices[indices[i + 2]] }
                        .Select(v => filter.transform.TransformPoint(v)).ToArray();
                    var n = Vector3.Cross(p[1] - p[0], p[2] - p[0]).normalized;
                    if (Mathf.Abs(n.y) > .08f || n.sqrMagnitude < .5f) continue;
                    n.y = 0; n.Normalize();
                    for (int edge = 0; edge < 3; edge++)
                    {
                        var a = p[edge]; var b = p[(edge + 1) % 3];
                        if (Mathf.Abs(a.y - b.y) > .025f || Mathf.Max(a.y, b.y) > owner.position.y + .5f) continue;
                        a.y = 0; b.y = 0;
                        if (Vector3.Distance(a, b) > .1f)
                            yield return new Wall { owner = owner, a = a, b = b, outward = n };
                    }
                }
                continue;
            }
            for (int i = 0; i + 5 < indices.Length; i += 6)
            {
                // Both structural stock and contour works use independent (0,1,2,0,2,3) quads.
                if (indices[i] != indices[i + 3] || indices[i + 2] != indices[i + 4]) continue;
                var p = new[] { vertices[indices[i]], vertices[indices[i + 1]], vertices[indices[i + 2]], vertices[indices[i + 5]] }
                    .Select(v => filter.transform.TransformPoint(v)).ToArray();
                var n = Vector3.Cross(p[1] - p[0], p[2] - p[0]).normalized;
                if (Mathf.Abs(n.y) > .08f) continue;
                var bottom = p.OrderBy(v => v.y).Take(2).ToArray();
                var a = bottom[0]; var b = bottom[1];
                a.y = 0; b.y = 0;
                if (Vector3.Distance(a, b) < .15f || (p.Max(v => v.y) - p.Min(v => v.y)) < .12f) continue;
                n.y = 0; n.Normalize();
                yield return new Wall { owner = owner, a = a, b = b, outward = n, stairs = stairs };
            }
        }
    }

    static IEnumerable<Wall> MergeWalls(IEnumerable<Wall> walls)
    {
        foreach (var group in walls.GroupBy(w => (w.owner, w.stairs,
            Mathf.RoundToInt(w.outward.x * 1000), Mathf.RoundToInt(w.outward.z * 1000),
            Mathf.RoundToInt(Vector3.Dot(w.a, w.outward) * 50))))
        {
            var first = group.First(); var tangent = Vector3.Cross(Vector3.up, first.outward);
            var spans = group.Select(w => (low: Mathf.Min(Vector3.Dot(w.a, tangent), Vector3.Dot(w.b, tangent)),
                high: Mathf.Max(Vector3.Dot(w.a, tangent), Vector3.Dot(w.b, tangent)))).OrderBy(s => s.low).ToArray();
            float low = spans[0].low, high = spans[0].high;
            Wall Segment(float from, float to) => new Wall { owner = first.owner, stairs = first.stairs, outward = first.outward,
                a = first.a + tangent * (from - Vector3.Dot(first.a, tangent)),
                b = first.a + tangent * (to - Vector3.Dot(first.a, tangent)) };
            foreach (var span in spans.Skip(1))
            {
                if (span.low > high + .025f) { yield return Segment(low, high); low = span.low; high = span.high; }
                else high = Mathf.Max(high, span.high);
            }
            yield return Segment(low, high);
        }
    }

    static void DressWall(Context c, Wall wall, Random rng)
    {
        float length = Vector3.Distance(wall.a, wall.b);
        int count = Mathf.Max(1, Mathf.CeilToInt(length / 2.3f));
        for (int i = 0; i < count; i++)
        {
            if (rng.NextDouble() > (wall.stairs ? .85 : .5)) continue;
            var at = Vector3.Lerp(wall.a, wall.b, (i + .5f) / count);
            float width = Next(rng, .35f, wall.stairs ? .65f : .95f);
            // Each side receives at most half the space outside a shared central lane.
            // This also prevents two separately dressed walls from closing a narrow alley.
            var tangent = (wall.b - wall.a).normalized;
            float gap = Mathf.Min(c.AlleyGap(at, wall.outward, wall.owner),
                c.AlleyGap(at + tangent * .6f, wall.outward, wall.owner), c.AlleyGap(at - tangent * .6f, wall.outward, wall.owner));
            width = Mathf.Min(width, (gap - ClearPassage) / 4.4f);
            if (width < .24f) continue;
            float along = Mathf.Min(length / count * .65f, Next(rng, .6f, 1.5f));
            // The near rim intersects the construction by 8 cm; the outer rim buries
            // into the sampled terrain, concealing a seam rather than floating above it.
            var center = at + wall.outward * (width - .08f);
            Heap(c, center, wall.outward, width, along, Next(rng, .16f, wall.stairs ? .42f : .62f), wall.owner, wall.stairs, rng);
        }
    }

    static void Heap(Context c, Vector3 center, Vector3 normal, float width, float along, float height, Transform owner, bool stairs, Random rng)
    {
        const int segments = 12, rings = 3;
        var tangent = Vector3.Cross(Vector3.up, normal);
        var points = new Vector3[rings, segments]; var radii = new float[segments];
        for (int i = 0; i < segments; i++) radii[i] = Next(rng, .84f, 1.08f);
        if (!c.Ground(center, out float ground, out var tile) || !c.Access(center, stairs ? 0 : .05f, stairs)) return;
        center.y = ground + height;
        var bounds = new Bounds(center, Vector3.zero);
        for (int r = 0; r < rings; r++)
        for (int s = 0; s < segments; s++)
        {
            float angle = s * Mathf.PI * 2 / segments, radial = (r + 1f) / rings;
            var p = center + (normal * (Mathf.Cos(angle) * width) + tangent * (Mathf.Sin(angle) * along)) * radial * radii[s];
            if (stairs)
            {
                // Keep every stair-side vertex outside the actual retaining face,
                // including the small irregularities of the buried outer rim.
                float outside = Vector3.Dot(p - center, normal) + width - .08f;
                if (outside < .015f) p += normal * (.015f - outside);
            }
            if (!c.Ground(p, out float y, out _) || !c.Access(p, stairs ? 0 : .05f, stairs) || Mathf.Abs(y - ground) > .65f) return;
            p.y = y + height * (1f - radial * radial) * Next(rng, .85f, 1.08f) - (r == rings - 1 ? .065f : 0);
            points[r, s] = p; bounds.Encapsulate(p);
        }
        if (c.Blocked(bounds, owner, true, center - normal * (width - .08f), normal)) return;
        var layer = c.Surface(tile, center, rng.Next(3) == 0);
        var key = (Mathf.FloorToInt(center.x / 32), Mathf.FloorToInt(center.z / 32), layer);
        if (!c.meshes.TryGetValue(key, out var geo)) c.meshes.Add(key, geo = new CovenantContourLayout.Geometry());
        // The normal/tangent basis winds counterclockwise when seen from above.
        for (int s = 0; s < segments; s++)
        {
            int next = (s + 1) % segments;
            geo.Quad(center, points[0, s], (points[0, s] + points[0, next]) * .5f, points[0, next]);
            for (int r = 0; r < rings - 1; r++)
                geo.Quad(points[r, next], points[r, s], points[r + 1, s], points[r + 1, next]);
        }
        c.placed.Add(bounds); c.heaps++;
    }

    static void BakeEarth(Context c)
    {
        int index = 0;
        foreach (var pair in c.meshes)
        {
            var layer = pair.Key.Item3;
            if (!c.materials.TryGetValue(layer, out var material))
            {
                material = new Material(Shader.Find("Standard")) { name = "Construction " + layer.name, enableInstancing = true };
                material.SetTexture("_MainTex", layer.diffuseTexture);
                material.SetTextureScale("_MainTex", new Vector2(1 / Mathf.Max(.1f, layer.tileSize.x), 1 / Mathf.Max(.1f, layer.tileSize.y)));
                material.SetTextureOffset("_MainTex", Vector2.Scale(layer.tileOffset, material.GetTextureScale("_MainTex")));
                material.SetTexture("_BumpMap", layer.normalMapTexture);
                material.SetTextureScale("_BumpMap", material.GetTextureScale("_MainTex"));
                material.SetTextureOffset("_BumpMap", material.GetTextureOffset("_MainTex"));
                material.SetFloat("_BumpScale", layer.normalScale);
                if (layer.normalMapTexture != null) material.EnableKeyword("_NORMALMAP");
                material.SetFloat("_Glossiness", .06f);
                AssetDatabase.CreateAsset(material, c.folder + "/Earth_" + c.materials.Count + ".mat");
                c.materials.Add(layer, material);
            }
            var mesh = pair.Value.Mesh("Construction earth " + index);
            // Spatial UVs keep terrain-sized texture detail continuous across adjoining heaps.
            mesh.uv = mesh.vertices.Select(v => new Vector2(v.x, v.z)).ToArray();
            mesh.RecalculateTangents();
            var origin = new Vector3(pair.Key.Item1 * 32, 0, pair.Key.Item2 * 32);
            mesh.vertices = mesh.vertices.Select(v => v - origin).ToArray(); mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, c.folder + "/Earth_" + index++ + ".asset");
            var go = new GameObject("Earth and rock " + pair.Key.Item1 + "_" + pair.Key.Item2 + " " + layer.name);
            go.transform.SetParent(c.root, false); go.transform.localPosition = origin;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>(); renderer.sharedMaterial = material;
            // Real, solid mounds; the underlying TerrainData and construction colliders stay intact.
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            ConfigureRendering(go, new[] { renderer }, .006f);
        }
    }

    static void DressAlley(Context c, Wall wall, GameObject[] prefabs, Random rng)
    {
        c.storageCounts.TryGetValue(wall.owner, out int stored);
        if (stored >= 6 || c.propCount >= 500) return;
        var tangent = (wall.b - wall.a).normalized;
        float length = Vector3.Distance(wall.a, wall.b);
        if (length < 2.4f) return;
        int slots = Mathf.Min(3, Mathf.FloorToInt(length / 2));
        for (int i = 0; i < slots; i++)
        {
            var at = Vector3.Lerp(wall.a, wall.b, (i + 1f) / (slots + 1));
            if (!c.Ground(at + wall.outward * .3f, out _, out _)) continue;
            float gap = c.AlleyGap(at, wall.outward, wall.owner);
            // A second actual building face must enclose the alley. Reserve a full
            // walking lane after accounting for the storage depth at this wall.
            if (float.IsInfinity(gap) || gap < ClearPassage + 1.1f) continue;
            for (int member = 0; member < 2; member++)
            {
                if (stored >= 6 || c.propCount >= 500) break;
                var p = at + tangent * (member == 0 ? -.48f : .48f);
                int before = c.propCount;
                float memberGap = Mathf.Min(gap, c.AlleyGap(p, wall.outward, wall.owner));
                PlaceProp(c, prefabs[(i + member) % prefabs.Length], p, wall.outward, memberGap, rng);
                stored += c.propCount - before;
            }
        }
        c.storageCounts[wall.owner] = stored;
    }

    static void PlaceProp(Context c, GameObject prefab, Vector3 at, Vector3 normal, float gap, Random rng)
    {
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, c.props);
        bool keep = false;
        try
        {
            instance.transform.SetPositionAndRotation(at, Quaternion.LookRotation(normal) * Quaternion.Euler(0, Next(rng, -9, 9), 0));
            var renderers = instance.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.enabled).ToArray();
            if (renderers.Length == 0) return;
            Bounds BoundsOf() { var b = renderers[0].bounds; foreach (var r in renderers) b.Encapsulate(r.bounds); return b; }
            var bounds = BoundsOf();
            if (bounds.size.y < .001f) return;
            float target = prefab.name.Contains("Barrel") ? .95f : .72f;
            instance.transform.localScale *= Mathf.Min(target / bounds.size.y, .9f / Mathf.Max(bounds.size.x, bounds.size.z));
            bounds = BoundsOf();
            float depth = Mathf.Abs(normal.x) * bounds.extents.x + Mathf.Abs(normal.z) * bounds.extents.z;
            var center = at + normal * (depth + .15f);
            if (2 * (2 * depth + .15f) + ClearPassage > gap || !c.Ground(center, out float ground, out _)) return;
            instance.transform.position += new Vector3(center.x - bounds.center.x, ground - bounds.min.y, center.z - bounds.center.z);
            bounds = BoundsOf();
            foreach (var p in Samples(bounds))
                if (!c.Access(p, .08f) || !c.Ground(p, out float edge, out _) || Mathf.Abs(edge - ground) > .15f) return;
            var clearance = bounds; clearance.Expand(.12f);
            if (c.Blocked(clearance, null, false)) return;
            foreach (var renderer in renderers)
                renderer.sharedMaterials = renderer.sharedMaterials.Select(CovenantSettlementDressing.ConvertMaterial).ToArray();
            // Storage is passive scenery, with a simple physical footprint and no vendor effects.
            PrefabUtility.UnpackPrefabInstance(instance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            foreach (var particle in instance.GetComponentsInChildren<ParticleSystem>(true)) UnityEngine.Object.DestroyImmediate(particle.gameObject);
            foreach (var collider in instance.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(collider);
            foreach (var body in instance.GetComponentsInChildren<Rigidbody>(true)) UnityEngine.Object.DestroyImmediate(body);
            var box = instance.AddComponent<BoxCollider>();
            // Use source mesh bounds in the prop's own frame. Rotating the world AABB
            // back into this frame would inflate boxes on diagonally oriented walls.
            var local = new Bounds(); bool found = false;
            foreach (var renderer in renderers)
            {
                var filter = renderer.GetComponent<MeshFilter>();
                if (filter == null || filter.sharedMesh == null) continue;
                foreach (var p in Samples(filter.sharedMesh.bounds))
                {
                    var point = instance.transform.InverseTransformPoint(filter.transform.TransformPoint(p));
                    if (!found) { local = new Bounds(point, Vector3.zero); found = true; }
                    else local.Encapsulate(point);
                }
            }
            if (!found) return;
            box.center = local.center; box.size = local.size;
            ConfigureRendering(instance, renderers, .009f);
            instance.name = "Alley - " + prefab.name;
            c.placed.Add(clearance); c.propCount++; keep = true;
        }
        finally { if (!keep) UnityEngine.Object.DestroyImmediate(instance); }
    }

    static void ConfigureRendering(GameObject root, MeshRenderer[] renderers, float cutoff)
    {
        foreach (var renderer in renderers)
            GameObjectUtility.SetStaticEditorFlags(renderer.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
        if (root.GetComponentInChildren<LODGroup>(true) != null) return;
        var lod = root.AddComponent<LODGroup>(); lod.fadeMode = LODFadeMode.None;
        lod.SetLODs(new[] { new LOD(cutoff, renderers.Cast<Renderer>().ToArray()) }); lod.RecalculateBounds();
    }

    static IEnumerable<Vector3> Samples(Bounds b)
    {
        yield return b.center;
        for (int x = 0; x <= 2; x++) for (int z = 0; z <= 2; z++) for (int y = 0; y <= 2; y++)
            yield return new Vector3(Mathf.Lerp(b.min.x, b.max.x, x / 2f), Mathf.Lerp(b.min.y, b.max.y, y / 2f), Mathf.Lerp(b.min.z, b.max.z, z / 2f));
    }

    static float Distance(Vector2 p, Vector2 a, Vector2 b)
    { var d = b - a; return Vector2.Distance(p, a + d * Mathf.Clamp01(Vector2.Dot(p - a, d) / Mathf.Max(.0001f, d.sqrMagnitude))); }
    static float Next(Random rng, float min, float max) => Mathf.Lerp(min, max, (float)rng.NextDouble());
    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        int slash = path.LastIndexOf('/'); EnsureFolder(path.Substring(0, slash));
        AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
    }
}
