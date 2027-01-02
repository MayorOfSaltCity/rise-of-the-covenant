using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Covenant.WorldBuilding
{
    internal static class WorldFloorMaterials
    {
        internal const string Ground = "$ground-floor", Boards = "floor_boards", Stone = "floor_stone", Charred = "floor_charred_boards";
        const string Root = "Assets/World/Generated";

        internal readonly struct Surface
        {
            internal readonly string Material;
            internal float Height => origin.y;
            readonly Vector3 origin, across, along, normal;
            readonly float width, depth;
            internal Surface(string material, Vector3 a, Vector3 b, Vector3 c)
            {
                Material = material; origin = a; across = (b - a).normalized; along = (c - a).normalized;
                width = Vector3.Distance(a, b); depth = Vector3.Distance(a, c); normal = Vector3.Cross(along, across).normalized;
            }
            internal Surface WithMaterial(string material) => new Surface(material, origin, origin + across * width, origin + along * depth);
            internal bool Contains(Vector3 point)
            {
                var offset = point - origin;
                float x = Vector3.Dot(offset, across), z = Vector3.Dot(offset, along);
                return Mathf.Abs(Vector3.Dot(offset, normal)) <= .015f && x >= -.015f && x <= width + .015f && z >= -.015f && z <= depth + .015f;
            }
        }

        internal static void Ensure(string root)
        {
            var shader = Shader.Find("Standard");
            if (!shader || !shader.isSupported) throw new InvalidOperationException("Standard floor shader unavailable.");
            void Create(string key, string sourceKey, Color tint, Vector2 scale, float gloss)
            {
                string path = root + "/Materials/" + key + ".mat";
                if (AssetDatabase.LoadAssetAtPath<Material>(path)) return; // keep subsequent authored floor edits
                var source = AssetDatabase.LoadAssetAtPath<Material>(root + "/Materials/" + sourceKey + ".mat");
                if (!source) throw new InvalidOperationException("Missing floor source material: " + sourceKey);
                var floor = new Material(shader) { name = key, enableInstancing = true };
                floor.SetColor("_Color", tint); floor.SetTexture("_MainTex", source.mainTexture);
                floor.SetTextureScale("_MainTex", scale);
                if (source.HasProperty("_BumpMap") && source.GetTexture("_BumpMap"))
                {
                    floor.SetTexture("_BumpMap", source.GetTexture("_BumpMap")); floor.SetTextureScale("_BumpMap", scale);
                    floor.SetFloat("_BumpScale", .55f); floor.EnableKeyword("_NORMALMAP");
                }
                var mask = source.HasProperty("_SurfaceMask") ? source.GetTexture("_SurfaceMask") : null;
                if (mask)
                {
                    // Shared mask convention already supplies Standard's metallic R / smoothness A.
                    floor.SetTexture("_MetallicGlossMap", mask); floor.SetTextureScale("_MetallicGlossMap", scale);
                    floor.SetFloat("_GlossMapScale", .6f); floor.EnableKeyword("_METALLICGLOSSMAP");
                }
                floor.SetFloat("_Metallic", 0); floor.SetFloat("_Glossiness", gloss);
                AssetDatabase.CreateAsset(floor, path);
            }
            Create(Boards, "timber", new Color(.82f, .76f, .66f), new Vector2(.8f, .4f), .2f);
            Create(Stone, "cobble", new Color(.84f, .86f, .84f), Vector2.one / 3f, .16f);
            Create(Charred, "charred", new Color(.72f, .72f, .72f), new Vector2(.8f, .4f), .05f);
        }

        // Geometry, vertex attributes and existing material indices stay intact. Only
        // upward floor triangles move into appended floor-material submeshes.
        internal static string[] Partition(Mesh mesh, string[] names, IReadOnlyList<Surface> surfaces, out int moved)
        {
            moved = 0;
            if (surfaces.Count == 0) return names;
            if (!mesh.isReadable || names.Length != mesh.subMeshCount) throw new InvalidOperationException("Floor material slots do not match the readable mesh: " + mesh.name);
            var materials = names.ToList();
            foreach (var material in surfaces.Select(s => s.Material).Distinct().OrderBy(s => s, StringComparer.Ordinal))
                if (!materials.Contains(material)) materials.Add(material);
            var triangles = new List<int>[materials.Count];
            for (int i = 0; i < triangles.Length; i++) triangles[i] = new List<int>();
            var vertices = mesh.vertices;
            var heights = new Dictionary<int,List<Surface>>();
            foreach(var floor in surfaces)
            {
                int key = Mathf.RoundToInt(floor.Height * 20);
                if(!heights.TryGetValue(key,out var entries)) heights.Add(key,entries=new List<Surface>());
                entries.Add(floor);
            }
            for (int sub = 0; sub < names.Length; sub++)
            {
                if (mesh.GetTopology(sub) != MeshTopology.Triangles) throw new InvalidOperationException("Non-triangle building submesh: " + mesh.name);
                var source = mesh.GetTriangles(sub);
                for (int t = 0; t < source.Length; t += 3)
                {
                    int a = source[t], b = source[t + 1], c = source[t + 2], target = sub;
                    var cross = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]);
                    if (cross.sqrMagnitude > 1e-12f && cross.normalized.y > .98f)
                    {
                        int height = Mathf.RoundToInt((vertices[a].y+vertices[b].y+vertices[c].y)/3*20);
                        bool found=false;
                        for(int key=height-1;key<=height+1&&!found;key++)
                            if(heights.TryGetValue(key,out var entries)) foreach(var floor in entries)
                                if(floor.Contains(vertices[a])&&floor.Contains(vertices[b])&&floor.Contains(vertices[c]))
                                {target=materials.IndexOf(floor.Material);found=true;break;}
                    }
                    if (target != sub) moved++;
                    triangles[target].Add(a); triangles[target].Add(b); triangles[target].Add(c);
                }
            }
            mesh.subMeshCount = triangles.Length;
            for (int i = 0; i < triangles.Length; i++) mesh.SetTriangles(triangles[i], i, false);
            return materials.ToArray();
        }

        sealed class MeshPlan
        {
            internal Mesh Mesh, Preview;
            internal string[] Before, After;
            internal int Triangles;
        }
        sealed class PrefabPlan
        {
            internal string Path;
            internal MeshPlan Body;
            internal Material[] Before;
        }

        [MenuItem("Covenant/World/Apply Separate Floor Materials")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play mode first.");
            CovenantPrefabLibraryAudit.RequireIdle();
            var scene = SceneManager.GetActiveScene();
            if (scene.path != "Assets/Scenes/GameWorld.unity") throw new InvalidOperationException("Open GameWorld first.");
            var meshes = new Dictionary<Mesh, MeshPlan>(); var prefabs = new List<PrefabPlan>();
            var sceneFilters = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MeshFilter>(true)).ToArray();
            var loadedBodies = new Dictionary<string,List<MeshFilter>>(StringComparer.Ordinal);
            foreach(var filter in sceneFilters)
            {
                if(!filter.sharedMesh || !PrefabUtility.IsAnyPrefabInstanceRoot(filter.gameObject) ||
                    !AssetDatabase.GetAssetPath(filter.sharedMesh).StartsWith(Root+"/",StringComparison.Ordinal))continue;
                string path=PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(filter.gameObject);
                if(string.IsNullOrEmpty(path))continue;
                if(!loadedBodies.TryGetValue(path,out var entries))loadedBodies.Add(path,entries=new List<MeshFilter>());
                entries.Add(filter);
            }
            MeshPlan Prepare(Mesh mesh, Material[] materials, IReadOnlyList<Surface> floors)
            {
                if (meshes.TryGetValue(mesh, out var existing)) return existing;
                if (!mesh.isReadable || mesh.subMeshCount != materials.Length || materials.Any(m => !m))
                    throw new InvalidOperationException("Building mesh/material contract mismatch: " + mesh.name);
                string path = AssetDatabase.GetAssetPath(mesh);
                if (!path.StartsWith(Root + "/", StringComparison.Ordinal)) throw new InvalidOperationException("Floor upgrade only edits generated-world meshes: " + path);
                var names = materials.Select(m => m.name).ToArray();
                var preview = UnityEngine.Object.Instantiate(mesh);
                preview.name = mesh.name;
                try
                {
                    var after = Partition(preview, names, floors, out int moved);
                    var plan = new MeshPlan { Mesh = mesh, Preview = preview, Before = names, After = after, Triangles = moved };
                    meshes.Add(mesh, plan); return plan;
                }
                catch { UnityEngine.Object.DestroyImmediate(preview); throw; }
            }
            try
            {
                WorldArchitecture.VisitFloorSurfaces((key, floors) =>
                {
                    string path = Root + "/Buildings/" + key + ".prefab";
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    if (!prefab) return;
                    var filter = prefab.GetComponent<MeshFilter>(); var renderer = prefab.GetComponent<MeshRenderer>();
                    if (!filter || !filter.sharedMesh || !renderer) return;
                    var materials = renderer.sharedMaterials;
                    var body = Prepare(filter.sharedMesh, materials, floors);
                    prefabs.Add(new PrefabPlan { Path = path, Body = body, Before = materials });
                    // The cloth rebuild consumes the original canonical mesh as well.
                    foreach (var candidate in new[] { Root + "/Buildings/" + key + ".asset", Root + "/CityCloth/" + key + "_Rigid.asset",
                        Root + "/CityCloth/" + key + "_RigidV2.asset", Root + "/ArchitectureBevel/" + key + "_Bevel.asset" })
                    {
                        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(candidate);
                        if (mesh && mesh.subMeshCount == materials.Length) Prepare(mesh, materials, floors);
                        else if (mesh && candidate == Root + "/Buildings/" + key + ".asset")
                            throw new InvalidOperationException("Canonical building and prefab material slots disagree: " + key);
                    }
                    if(loadedBodies.TryGetValue(path,out var loadedFilters))foreach(var loaded in loadedFilters)
                        if(loaded.TryGetComponent<MeshRenderer>(out var loadedRenderer))
                            Prepare(loaded.sharedMesh,loadedRenderer.sharedMaterials,floors);
                });
                int count = meshes.Values.Sum(p => p.Triangles);
                if (count == 0) { Debug.Log("Building floor faces already have separate materials, or no matching floor faces were found."); return; }
                if (!EditorUtility.DisplayDialog("Separate building floor materials",
                    $"Assign independent plank, stone-paving and charred-board floor materials to {count:N0} floor triangles? Vertex positions, UVs, walls, furniture and collision geometry stay intact. Recovery copies go to Logs/BuildingFloorMaterials.", "Apply", "Cancel")) return;
                AssetDatabase.SaveAssets();
                if(!EditorSceneManager.SaveScene(scene))throw new InvalidOperationException("Could not save GameWorld before creating the floor-material recovery copy.");
                string backup = "Logs/BuildingFloorMaterials/" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmssfff");
                void Copy(string path)
                {
                    if (!File.Exists(path)) return;
                    string target = Path.Combine(backup, path); Directory.CreateDirectory(Path.GetDirectoryName(target)); File.Copy(path, target, false);
                }
                Copy(scene.path); foreach (var plan in meshes.Values) Copy(AssetDatabase.GetAssetPath(plan.Mesh));
                foreach (var plan in prefabs) Copy(plan.Path);
                Ensure(Root);
                Material FloorMaterial(string key) => AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/" + key + ".mat") ??
                    throw new InvalidOperationException("Missing independent floor material: " + key);
                Material[] Updated(Material[] original, MeshPlan plan)
                {
                    if (original.Length != plan.Before.Length && original.Length != plan.After.Length)
                        throw new InvalidOperationException("A loaded building has unrelated material-slot overrides: " + plan.Mesh.name);
                    var result = new Material[plan.After.Length]; Array.Copy(original, result, Mathf.Min(original.Length, result.Length));
                    for (int i = plan.Before.Length; i < result.Length; i++) result[i] = FloorMaterial(plan.After[i]);
                    return result;
                }
                // Capture live renderer arrays before prefab propagation can resize them.
                var live = new List<(MeshRenderer renderer, MeshPlan plan, Material[] materials)>();
                foreach (var filter in sceneFilters)
                    if (filter.sharedMesh && meshes.TryGetValue(filter.sharedMesh, out var plan) && filter.TryGetComponent<MeshRenderer>(out var renderer))
                        live.Add((renderer, plan, Updated(renderer.sharedMaterials, plan)));
                foreach (var plan in meshes.Values)
                {
                    Undo.RegisterCompleteObjectUndo(plan.Mesh, "Assign floor material faces");
                    EditorUtility.CopySerialized(plan.Preview, plan.Mesh); EditorUtility.SetDirty(plan.Mesh);
                }
                foreach (var plan in prefabs)
                {
                    var prefab = PrefabUtility.LoadPrefabContents(plan.Path);
                    try
                    {
                        prefab.GetComponent<MeshRenderer>().sharedMaterials = Updated(plan.Before, plan.Body);
                        if (!PrefabUtility.SaveAsPrefabAsset(prefab, plan.Path)) throw new InvalidOperationException("Could not save floor material slots: " + plan.Path);
                    }
                    finally { PrefabUtility.UnloadPrefabContents(prefab); }
                }
                foreach (var item in live)
                {
                    Undo.RecordObject(item.renderer, "Assign independent floor materials");
                    item.renderer.sharedMaterials = item.materials;
                    if(PrefabUtility.IsPartOfPrefabInstance(item.renderer))PrefabUtility.RecordPrefabInstancePropertyModifications(item.renderer);
                    EditorUtility.SetDirty(item.renderer);
                }
                AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(scene);
                Debug.Log($"BUILDING_FLOOR_MATERIALS_APPLIED triangles={count} prefabs={prefabs.Count} backup={backup}. Save GameWorld.");
            }
            finally { foreach (var plan in meshes.Values) if (plan.Preview) UnityEngine.Object.DestroyImmediate(plan.Preview); }
        }
    }
}
