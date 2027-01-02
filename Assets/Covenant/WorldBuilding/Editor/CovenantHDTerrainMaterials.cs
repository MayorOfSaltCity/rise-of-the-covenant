using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class CovenantHDTerrainMaterials
{
    const string Root = "Assets/World/Textures/HD/";
    static readonly Dictionary<string, string> Sets = new Dictionary<string, string>
    {
        {"grass", "leafy_grass"}, {"forest_grass", "leafy_grass"},
        {"rock", "rocky_terrain_02"}, {"soil", "farm_soil"},
        {"dirt", "grass_path_3"}, {"paving", "cobblestone_floor_09"}
    };

    static Texture2D PackSmoothness(string set)
    {
        string prefix = Root + set + "/" + set;
        string source = prefix + "_rough_4k.exr";
        if (set == "grass_path_3") source = prefix + "_rough_4k.jpg";
        var rough = AssetDatabase.LoadAssetAtPath<Texture2D>(source);
        if (!rough) throw new InvalidOperationException("Missing roughness: " + source);
        string output = prefix + "_terrain_diffuse_smoothness.png";
        var diffuse = AssetDatabase.LoadAssetAtPath<Texture2D>(prefix + "_diff_4k.jpg");
        if (!diffuse) throw new InvalidOperationException("Missing diffuse: " + prefix);
        int size = 2048;
        var previous = RenderTexture.active;
        var rt = RenderTexture.GetTemporary(size, size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
        var pixels = new Texture2D(size, size, TextureFormat.RGBA32, false, true);
        try
        {
            Graphics.Blit(rough, rt);
            RenderTexture.active = rt;
            pixels.ReadPixels(new Rect(0, 0, size, size), 0, 0);
            var roughness = pixels.GetPixels32();
            Graphics.Blit(diffuse, rt);
            pixels.ReadPixels(new Rect(0, 0, size, size), 0, 0);
            var colors = pixels.GetPixels32();
            for (int i = 0; i < colors.Length; i++)
            {
                var p = colors[i];
                if (QualitySettings.activeColorSpace == ColorSpace.Linear)
                {
                    p.r = (byte)Mathf.RoundToInt(Mathf.LinearToGammaSpace(p.r / 255f) * 255f);
                    p.g = (byte)Mathf.RoundToInt(Mathf.LinearToGammaSpace(p.g / 255f) * 255f);
                    p.b = (byte)Mathf.RoundToInt(Mathf.LinearToGammaSpace(p.b / 255f) * 255f);
                }
                p.a = (byte)(255 - roughness[i].r);
                colors[i] = p;
            }
            pixels.SetPixels32(colors);
            pixels.Apply();
            File.WriteAllBytes(output, pixels.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt);
            UnityEngine.Object.DestroyImmediate(pixels);
        }
        AssetDatabase.ImportAsset(output, ImportAssetOptions.ForceSynchronousImport);
        var importer = (TextureImporter)AssetImporter.GetAtPath(output);
        importer.sRGBTexture = true;
        importer.alphaSource = TextureImporterAlphaSource.FromInput;
        importer.alphaIsTransparency = false;
        importer.mipmapEnabled = true;
        importer.maxTextureSize = size;
        importer.wrapMode = TextureWrapMode.Repeat;
        importer.anisoLevel = 8;
        importer.textureCompression = TextureImporterCompression.Compressed;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(output);
    }

    // Unity terrain mask convention: R metallic, G AO, B height, A smoothness.
    static Texture2D PackTerrainMask(string set)
    {
        string prefix = Root + set + "/" + set;
        var height = AssetDatabase.LoadAssetAtPath<Texture2D>(prefix + "_disp_4k.png");
        var rough = AssetDatabase.LoadAssetAtPath<Texture2D>(prefix + (set == "grass_path_3" ? "_rough_4k.jpg" : "_rough_4k.exr"));
        if (!height || !rough) throw new InvalidOperationException("Missing height or roughness: " + prefix);
        const int size = 2048;
        string output = prefix + "_terrain_mask.png";
        var previous = RenderTexture.active;
        var rt = RenderTexture.GetTemporary(size, size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
        var pixels = new Texture2D(size, size, TextureFormat.RGBA32, false, true);
        try
        {
            Graphics.Blit(height, rt);
            RenderTexture.active = rt;
            pixels.ReadPixels(new Rect(0, 0, size, size), 0, 0);
            var heights = pixels.GetPixels32();
            Graphics.Blit(rough, rt);
            pixels.ReadPixels(new Rect(0, 0, size, size), 0, 0);
            var values = pixels.GetPixels32();
            for (int i = 0; i < values.Length; i++)
                values[i] = new Color32(0, 255, heights[i].r, (byte)(255 - values[i].r));
            pixels.SetPixels32(values);
            pixels.Apply();
            File.WriteAllBytes(output, pixels.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt);
            UnityEngine.Object.DestroyImmediate(pixels);
        }
        AssetDatabase.ImportAsset(output, ImportAssetOptions.ForceSynchronousImport);
        var importer = (TextureImporter)AssetImporter.GetAtPath(output);
        importer.sRGBTexture = false;
        importer.alphaSource = TextureImporterAlphaSource.FromInput;
        importer.alphaIsTransparency = false;
        importer.mipmapEnabled = true;
        importer.maxTextureSize = size;
        importer.wrapMode = TextureWrapMode.Repeat;
        importer.anisoLevel = 8;
        importer.textureCompression = TextureImporterCompression.Compressed;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(output);
    }

    [MenuItem("Covenant/World/Apply HD Terrain Materials")]
    public static void Apply() => ApplySets(Sets);

    [MenuItem("Covenant/World/Repair Grass and Ground Anchors")]
    public static void RepairGrassAndGroundAnchors()
    {
        if (!ApplySets(new Dictionary<string, string> { {"grass", "leafy_grass"}, {"forest_grass", "leafy_grass"} })) return;
        Covenant.WorldBuilding.CovenantGroundAnchors.Refresh();
        AssetDatabase.SaveAssets();
    }

    static bool ApplySets(Dictionary<string, string> sets)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play mode first.");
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
                if (layer && sets.ContainsKey(layer.name)) layers.Add(layer);
        }
        if (layers.Count == 0) throw new InvalidOperationException("No matching terrain layers found.");
        Covenant.WorldBuilding.CovenantTerrainWeatherBinding.RequireShaders();
        Covenant.WorldBuilding.CovenantTerrainHeightBinding.Validate(terrains);
        var maps = new Dictionary<string, (Texture2D diffuse, Texture2D normal)>();
        foreach (var pair in sets)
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
            "Replace albedo and normal maps on existing shared terrain layers? Heights, paint weights and layer order remain unchanged.", "Apply", "Cancel")) return false;
        var packed = new Dictionary<string, Texture2D>();
        var masks = new Dictionary<string, Texture2D>();
        foreach (var set in new HashSet<string>(sets.Values))
        {
            packed.Add(set, PackSmoothness(set));
            masks.Add(set, PackTerrainMask(set));
        }
        foreach (var layer in layers)
        {
            Undo.RecordObject(layer, "Apply HD terrain textures");
            var map = maps[layer.name];
            layer.diffuseTexture = packed[sets[layer.name]];
            layer.normalMapTexture = map.normal;
            layer.normalScale = 1f;
            layer.metallic = 0f;
            layer.smoothness = 1f;
            layer.smoothnessSource = TerrainLayerSmoothnessSource.DiffuseAlphaChannel;
            layer.maskMapTexture = masks[sets[layer.name]];
            layer.maskMapRemapMin = Vector4.zero;
            layer.maskMapRemapMax = Vector4.one;
            EditorUtility.SetDirty(layer);
        }
        foreach (var terrain in terrains)
        {
            terrain.terrainData.SetBaseMapDirty();
            terrain.Flush();
        }
        AssetDatabase.SaveAssets();
        Covenant.WorldBuilding.CovenantTerrainWeatherBinding.Refresh(terrains);
        AssetDatabase.SaveAssets();
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("HD terrain textures, height bindings and weather materials applied to " + layers.Count + " layers. Sand and ash unchanged.");
        return true;
    }
}
