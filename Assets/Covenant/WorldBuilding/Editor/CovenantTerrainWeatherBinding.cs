using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Covenant.WorldBuilding
{
    internal static class CovenantTerrainWeatherBinding
    {
        const string Folder = "Assets/World/Generated/TerrainWeatherMaterials";
        [MenuItem("Covenant/World/Bind Terrain Weather Materials")]
        public static void Bind()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play mode first.");
            CovenantPrefabLibraryAudit.RequireIdle();
            var scene = SceneManager.GetActiveScene();
            if (scene.path != "Assets/Scenes/GameWorld.unity")
                throw new InvalidOperationException("Open GameWorld first.");
            var shader = Resources.Load<Shader>("CovenantTerrainSurface");
            var add = Resources.Load<Shader>("CovenantTerrainSurfaceAddPass");
            if (!shader || !add || !shader.isSupported || !add.isSupported ||
                ShaderUtil.ShaderHasError(shader) || ShaderUtil.ShaderHasError(add))
                throw new InvalidOperationException("Terrain weather shaders unavailable or contain errors.");
            var tiles = new List<Terrain>();
            var masks = new Dictionary<TerrainData, Texture2D>();
            foreach (var root in scene.GetRootGameObjects())
            foreach (var terrain in root.GetComponentsInChildren<Terrain>(true))
            {
                if (!terrain.terrainData) continue;
                tiles.Add(terrain);
                var data = terrain.terrainData;
                if (masks.ContainsKey(data)) continue;
                var mask = AssetDatabase.LoadAssetAtPath<Texture2D>(CovenantTerrainDepressions.MaskPath(data));
                if (!mask || mask.width != data.heightmapResolution || mask.height != data.heightmapResolution)
                    throw new InvalidOperationException("Generate depression masks first: " + data.name);
                masks.Add(data, mask);
            }
            if (tiles.Count == 0) throw new InvalidOperationException("No terrain tiles found.");
            if (!EditorUtility.DisplayDialog("Bind terrain weather",
                "Assign weather materials to " + tiles.Count + " terrain tiles? Existing heights, layers and paint remain unchanged.",
                "Bind", "Cancel")) return;
            if (!AssetDatabase.IsValidFolder(Folder))
                AssetDatabase.CreateFolder("Assets/World/Generated", "TerrainWeatherMaterials");
            foreach (var terrain in tiles)
            {
                var data = terrain.terrainData;
                string guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(data));
                string path = Folder + "/" + guid + ".mat";
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!material)
                {
                    material = new Material(shader) { name = data.name + "_Weather" };
                    AssetDatabase.CreateAsset(material, path);
                }
                Undo.RecordObject(material, "Bind terrain weather material");
                material.shader = shader;
                material.SetTexture("_CovenantDepressionMask", masks[data]);
                material.enableInstancing = true;
                EditorUtility.SetDirty(material);
                Undo.RecordObject(terrain, "Bind terrain weather material");
                terrain.materialTemplate = material;
                terrain.Flush();
                EditorUtility.SetDirty(terrain);
            }
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log("Bound terrain weather materials to " + tiles.Count + " tiles. Save GameWorld. Legacy overlay remains until retirement.");
        }
    }
}
