using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>Read-only checks for the original generated building library. No vendor imports or scene writes.</summary>
public static class CovenantPrefabLibraryAudit
{
    const string Folder = "Assets/World/Generated/Buildings";

    internal static void RequireIdle()
    {
        if (EditorApplication.isUpdating || EditorApplication.isCompiling ||
            EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Wait for Unity to finish importing/compiling and leave Play mode before running architecture tools.");
    }

    [MenuItem("Covenant/Architecture/Verify Generated Prefab Library (Read Only)")]
    public static void Verify()
    {
        RequireIdle();
        if (!AssetDatabase.IsValidFolder(Folder))
            throw new InvalidOperationException("Missing committed building library: " + Folder);

        var paths = AssetDatabase.FindAssets("t:Prefab", new[] { Folder })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => p.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
            .OrderBy(p => p, StringComparer.Ordinal).ToArray();
        if (paths.Length == 0) throw new InvalidOperationException("No building prefabs found.");
        var errors = new List<string>();
        foreach (var path in paths)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
            {
                errors.Add(path + ": prefab could not be loaded");
                continue;
            }

            string meshPath = path.Substring(0, path.Length - ".prefab".Length) + ".asset";
            var expected = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            var filter = prefab.GetComponent<MeshFilter>();
            var collider = prefab.GetComponent<MeshCollider>();
            var renderer = prefab.GetComponent<MeshRenderer>();
            var lod = prefab.GetComponent<LODGroup>();
            if (expected == null || expected.vertexCount == 0 ||
                filter == null || filter.sharedMesh != expected ||
                collider == null || collider.sharedMesh != expected)
                errors.Add(path + ": missing, empty or inconsistent mesh/collider reference");
            if (renderer == null || renderer.sharedMaterials.Length == 0 ||
                renderer.sharedMaterials.Any(m => m == null || m.shader == null ||
                    m.shader.name == "Hidden/InternalErrorShader") ||
                expected != null && renderer.sharedMaterials.Length != expected.subMeshCount)
                errors.Add(path + ": missing material/shader or wrong material slot count");
            if (lod == null || renderer == null || !lod.GetLODs().Any(l => l.renderers.Contains(renderer)))
                errors.Add(path + ": missing LOD renderer reference");
            if (prefab.GetComponentsInChildren<MonoBehaviour>(true).Length != 0 ||
                prefab.GetComponentsInChildren<Transform>(true).Any(t =>
                    GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) != 0))
                errors.Add(path + ": unexpected component script; generated buildings must be passive assets");
            if (prefab.GetComponentsInChildren<Transform>(true).Any(t =>
                    t != prefab.transform && PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)))
                errors.Add(path + ": unexpected nested prefab");
        }
        if (errors.Count != 0)
            throw new InvalidOperationException("Generated prefab verification failed:\n" + string.Join("\n", errors));
        Debug.Log("COVENANT_PREFAB_LIBRARY_VERIFIED: " + paths.Length +
            " passive building prefabs; mesh, collider, material and LOD references verified.");
    }
}
