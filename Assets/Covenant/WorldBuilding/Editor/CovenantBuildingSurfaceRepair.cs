using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Covenant.Weathering;

namespace Covenant.WorldBuilding
{
    /// <summary>Repairs generated building references without touching placements, terrain or custom meshes.</summary>
    internal static class CovenantBuildingSurfaceRepair
    {
        const string Root = "Assets/World/Generated/";
        const string Buildings = Root + "Buildings/";

        [MenuItem("Covenant/World/Repair Building Materials")]
        public static void Repair()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play mode before repairing building materials.");
            CovenantPrefabLibraryAudit.RequireIdle();
            var shader = Resources.Load<Shader>("CovenantBuildingWear");
            if (shader == null || !shader.isSupported || ShaderUtil.ShaderHasError(shader))
                throw new InvalidOperationException("Building wear shader unavailable.");
            int materials = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { Root + "Materials" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string key = Path.GetFileNameWithoutExtension(path);
                if (!WorldWearPolicy.IsMasonry(key) && !WorldWearPolicy.IsPlaster(key) && !WorldWearPolicy.IsTimber(key)) continue;
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "Textures/" + key + ".png");
                var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "Textures/" + key + "_n.png");
                var mask = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "Textures/" + key + "_pbr.png");
                if (material == null || albedo == null || normal == null)
                {
                    Debug.LogWarning("Missing generated surface maps: " + key);
                    continue;
                }
                Undo.RecordObject(material, "Repair generated building material");
                if (!WorldWearPolicy.Configure(material, shader)) continue;
                float metres = key == "brick" ? 2.5f : key == "marble" ? 5f : WorldWearPolicy.IsTimber(key) ? 2f : 4f;
                var scale = Vector2.one / metres;
                material.SetTexture("_MainTex", albedo);
                material.SetTextureScale("_MainTex", scale);
                material.SetTexture("_BumpMap", normal);
                material.SetTextureScale("_BumpMap", scale);
                material.EnableKeyword("_NORMALMAP");
                material.SetTexture("_SurfaceMask", mask);
                material.SetFloat("_UseSurfaceMask", mask != null ? 1 : 0);
                if (mask == null && !WorldWearPolicy.IsTimber(key))
                    Debug.LogWarning("Missing physical height map: " + key + ". Use the existing wall or plaster rebuild command.");
                EditorUtility.SetDirty(material);
                materials++;
            }
            int repaired = RepairLoadedMeshes();
            AssetDatabase.SaveAssets();
            Debug.Log($"COVENANT_BUILDING_MATERIAL_REPAIR materials={materials} meshOverrides={repaired}. Save scene if repaired.");
        }

        // The generated mesh variants are interchangeable only with the corresponding
        // material order, not with arbitrary revisions of the original prefab.
        static bool IsGeneratedMesh(Mesh mesh, string key)
        {
            if (mesh == null) return false;
            string path = AssetDatabase.GetAssetPath(mesh);
            return path == Buildings + key + ".asset"
                || path == Root + "CityCloth/" + key + "_Rigid.asset"
                || path == Root + "CityCloth/" + key + "_RigidV2.asset"
                || path == Root + "ArchitectureBevel/" + key + "_Bevel.asset";
        }

        internal static int RepairLoadedMeshes(System.Collections.Generic.ISet<string> keys=null)
        {
            int repaired = 0;
            foreach (var filter in UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (filter == null || !filter.gameObject.scene.IsValid() || !PrefabUtility.IsAnyPrefabInstanceRoot(filter.gameObject)) continue;
                string path = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(filter.gameObject);
                if (string.IsNullOrEmpty(path) || !path.StartsWith(Buildings, StringComparison.Ordinal)) continue;
                string key = Path.GetFileNameWithoutExtension(path);
                if(keys!=null&&!keys.Contains(key))continue;
                var source = PrefabUtility.GetCorrespondingObjectFromSource(filter);
                if (source == null || !IsGeneratedMesh(source.sharedMesh, key)) continue;
                bool altered = false;
                if (filter.sharedMesh != source.sharedMesh && IsGeneratedMesh(filter.sharedMesh, key))
                    altered |= RevertMesh(filter);
                var collider = filter.GetComponent<MeshCollider>();
                var sourceCollider = collider != null ? PrefabUtility.GetCorrespondingObjectFromSource(collider) : null;
                if (sourceCollider != null && collider.sharedMesh != sourceCollider.sharedMesh
                    && IsGeneratedMesh(collider.sharedMesh, key) && IsGeneratedMesh(sourceCollider.sharedMesh, key))
                    altered |= RevertMesh(collider);
                // Generated mesh and material slots are a single presentation contract.
                // Revert stale generated material arrays, but preserve custom material assets.
                var renderer = filter.GetComponent<MeshRenderer>();
                var sourceRenderer = renderer != null ? PrefabUtility.GetCorrespondingObjectFromSource(renderer) : null;
                if (renderer != null && sourceRenderer != null && filter.sharedMesh == source.sharedMesh
                    && sourceRenderer.sharedMaterials.Length == filter.sharedMesh.subMeshCount)
                {
                    var current = renderer.sharedMaterials;
                    var expected = sourceRenderer.sharedMaterials;
                    bool generated = Array.TrueForAll(current, m => m != null &&
                        AssetDatabase.GetAssetPath(m).StartsWith(Root + "Materials/", StringComparison.Ordinal));
                    if (generated && !System.Linq.Enumerable.SequenceEqual(current, expected))
                    {
                        Undo.RecordObject(renderer, "Restore generated building material slots");
                        renderer.sharedMaterials = expected;
                        PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                        altered = true;
                    }
                }
                if (!altered) continue;
                EditorSceneManager.MarkSceneDirty(filter.gameObject.scene);
                repaired++;
            }
            return repaired;
        }

        static bool RevertMesh(Component component)
        {
            var property = new SerializedObject(component).FindProperty("m_Mesh");
            if (property == null || !property.prefabOverride) return false;
            PrefabUtility.RevertPropertyOverride(property, InteractionMode.UserAction);
            return true;
        }
    }
}
