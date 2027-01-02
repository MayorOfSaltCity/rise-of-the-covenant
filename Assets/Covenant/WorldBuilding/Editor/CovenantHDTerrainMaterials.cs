using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class CovenantHDTerrainMaterials
{
    const string Root = "Assets/World/Textures/HD/";
    static readonly Dictionary<string, string> Sets = new Dictionary<string, string>
    {
        {"grass", "grass_ground"}, {"forest_grass", "leafy_grass"},
        {"rock", "rocky_terrain_02"}, {"soil", "farm_soil"},
        {"dirt", "grass_path_3"}, {"paving", "cobblestone_floor_09"}
    };

    [MenuItem("Covenant/World/Apply HD Terrain Materials")]
    public static void Apply()
    {
        CovenantPrefabLibraryAudit.RequireIdle();
        var scene = SceneManager.GetActiveScene();
        if (scene.path != "Assets/Scenes/GameWorld.unity")
            throw new InvalidOperationException("Open GameWorld first.");
        var layers = new HashSet<TerrainLayer>();
        var terrains = new List<Terrain>();
        foreach (var root in scene.GetRootGameObjects())
        foreach (var terrain in root.GetComponentsInChildren<Terrain>(true))
        {
            if (!terrain.terrainData) continue;
            terrains.Add(terrain);
            foreach (var layer in terrain.terrainData.terrainLayers)
                if (layer && Sets.ContainsKey(layer.name)) layers.Add(layer);
        }
        if (layers.Count == 0) throw new InvalidOperationException("No matching terrain layers found.");
        var maps = new Dictionary<string, (Texture2D diffuse, Texture2D normal)>();
        foreach (var pair in Sets)
        {
            string prefix = Root + pair.Value + "/" + pair.Value;
            var diffuse = AssetDatabase.LoadAssetAtPath<Texture2D>(prefix + "_diff_4k.jpg");
            var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(prefix + "_nor_gl_4k.exr");
            if (!diffuse || !normal) throw new InvalidOperationException("Missing indexed textures: " + prefix);
            maps.Add(pair.Key, (diffuse, normal));
        }
        foreach (var layer in layers)
            if (string.IsNullOrEmpty(AssetDatabase.GetAssetPath(layer)))
                throw new InvalidOperationException("Unsaved terrain layer: " + layer.name);
        if (!EditorUtility.DisplayDialog("Apply HD terrain materials",
            "Replace albedo and normal maps on existing shared terrain layers? Heights, paint weights and layer order remain unchanged.", "Apply", "Cancel")) return;
        foreach (var layer in layers)
        {
            Undo.RecordObject(layer, "Apply HD terrain textures");
            var map = maps[layer.name];
            layer.diffuseTexture = map.diffuse;
            layer.normalMapTexture = map.normal;
            layer.normalScale = 1f;
            layer.metallic = 0f;
            layer.smoothness = 0f;
            layer.maskMapTexture = null;
            EditorUtility.SetDirty(layer);
        }
        foreach (var terrain in terrains)
        {
            terrain.terrainData.SetBaseMapDirty();
            terrain.Flush();
        }
        AssetDatabase.SaveAssets();
        Debug.Log("HD terrain textures applied to " + layers.Count + " layers. Sand and ash unchanged. Roughness and height integration pending.");
    }
}
