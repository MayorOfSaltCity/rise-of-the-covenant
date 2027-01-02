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
        internal static Material ExistingMaterial(TerrainData data) => AssetDatabase.LoadAssetAtPath<Material>(
            Folder + "/" + AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(data)) + ".mat");

        // Called after terrain paint/height changes; no nested confirmation dialogs.
        internal static void Refresh(List<Terrain> tiles)
        {
            var shader = RequireShaders();
            CovenantTerrainHeightBinding.Validate(tiles);
            BindTiles(tiles, CovenantTerrainDepressions.GenerateForTiles(tiles), shader);
        }

        internal static Shader RequireShaders()
        {
            if (!SystemInfo.supports2DArrayTextures || !SystemInfo.SupportsTextureFormat(TextureFormat.R8))
                throw new InvalidOperationException("Terrain weather requires R8 texture arrays.");
            var shader = Resources.Load<Shader>("CovenantTerrainSurface");
            var add = Resources.Load<Shader>("CovenantTerrainSurfaceAddPass");
            var distant = Resources.Load<Shader>("CovenantTerrainSurfaceBase");
            if (!shader || !add || !distant || !shader.isSupported || !add.isSupported || !distant.isSupported ||
                ShaderUtil.ShaderHasError(shader) || ShaderUtil.ShaderHasError(add) || ShaderUtil.ShaderHasError(distant))
                throw new InvalidOperationException("Terrain weather shaders unavailable or contain errors.");
            return shader;
        }
        [MenuItem("Covenant/World/Bind Terrain Weather Materials")]
        public static void Bind()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play mode first.");
            CovenantPrefabLibraryAudit.RequireIdle();
            var scene = SceneManager.GetActiveScene();
            if (scene.path != "Assets/Scenes/GameWorld.unity")
                throw new InvalidOperationException("Open GameWorld first.");
            var shader = RequireShaders();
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
            BindTiles(tiles, masks, shader);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log("Bound terrain weather and shared eight-layer height maps to " + tiles.Count + " tiles. Save GameWorld.");
        }

        internal static void BindTiles(List<Terrain> tiles, Dictionary<TerrainData, Texture2D> masks, Shader shader)
        {
            var heights = CovenantTerrainHeightBinding.Prepare(tiles);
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
                CovenantTerrainHeightBinding.Bind(material, heights[data]);
                material.enableInstancing = true;
                EditorUtility.SetDirty(material);
                Undo.RecordObject(terrain, "Bind terrain weather material");
                terrain.materialTemplate = material;
                data.SetBaseMapDirty();
                terrain.Flush();
                EditorUtility.SetDirty(terrain);
            }
        }
    }
}
