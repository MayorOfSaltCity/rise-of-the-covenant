using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Covenant.WorldBuilding
{
    internal static class CovenantTerrainHeightBinding
    {
        const string Folder = "Assets/World/Generated/TerrainHeightMaps";
        const int Size = 2048;

        internal static void Validate(List<Terrain> terrains)
        {
            if (!SystemInfo.supports2DArrayTextures || !SystemInfo.SupportsTextureFormat(TextureFormat.R8))
                throw new InvalidOperationException("Terrain height binding requires R8 texture arrays.");
            foreach (var terrain in terrains)
            {
                var data = terrain.terrainData;
                if (data.terrainLayers.Length == 0 || data.terrainLayers.Length > 8 || data.alphamapTextureCount > 2)
                    throw new InvalidOperationException("Weather height binding supports up to eight painted layers: " + data.name);
                if (string.IsNullOrEmpty(AssetDatabase.GetAssetPath(data)))
                    throw new InvalidOperationException("Save terrain data before binding weather: " + data.name);
                foreach (var layer in data.terrainLayers)
                    if (!layer || string.IsNullOrEmpty(AssetDatabase.GetAssetPath(layer)))
                        throw new InvalidOperationException("Terrain weather requires saved, non-null layer assets: " + data.name);
            }
        }

        internal static Dictionary<TerrainData, Texture2DArray> Prepare(List<Terrain> terrains)
        {
            Validate(terrains);
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/World/Generated", "TerrainHeightMaps");
            var shared = new Dictionary<string, Texture2DArray>();
            var result = new Dictionary<TerrainData, Texture2DArray>();
            foreach (var terrain in terrains)
            {
                var data = terrain.terrainData;
                if (result.ContainsKey(data)) continue;
                var key = new StringBuilder();
                foreach (var layer in data.terrainLayers)
                    key.Append(layer ? AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(layer)) : "none").Append(';');
                string id = Hash128.Compute(key.ToString()).ToString();
                if (!shared.TryGetValue(id, out var array))
                {
                    array = Build(data.terrainLayers, Folder + "/" + id + ".asset");
                    shared.Add(id, array);
                }
                result.Add(data, array);
            }
            return result;
        }

        static Texture2DArray Build(TerrainLayer[] layers, string path)
        {
            var array = new Texture2DArray(Size, Size, 8, TextureFormat.R8, true, true)
            { name = "Shared terrain micro heights", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
            var bytes = new byte[Size * Size];
            var readback = new Texture2D(Size, Size, TextureFormat.RGBA32, false, true);
            var previous = RenderTexture.active;
            var rt = RenderTexture.GetTemporary(Size, Size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            try
            {
                for (int i = 0; i < 8; i++)
                {
                    var layer = i < layers.Length ? layers[i] : null;
                    if (layer && layer.maskMapTexture)
                    {
                        Graphics.Blit(layer.maskMapTexture, rt); RenderTexture.active = rt;
                        readback.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
                        var colors = readback.GetPixels32();
                        for (int pixel = 0; pixel < bytes.Length; pixel++)
                            bytes[pixel] = (byte)Mathf.RoundToInt(255 * Mathf.Clamp01(Mathf.Lerp(
                                layer.maskMapRemapMin.z, layer.maskMapRemapMax.z, colors[pixel].b / 255f)));
                    }
                    else for (int pixel = 0; pixel < bytes.Length; pixel++) bytes[pixel] = 128;
                    array.SetPixelData(bytes, 0, i);
                }
                array.Apply(true, true);
                var existing = AssetDatabase.LoadAssetAtPath<Texture2DArray>(path);
                if (!existing) { AssetDatabase.CreateAsset(array, path); return array; }
                EditorUtility.CopySerialized(array, existing); EditorUtility.SetDirty(existing);
                return existing;
            }
            finally
            {
                RenderTexture.active = previous; RenderTexture.ReleaseTemporary(rt);
                UnityEngine.Object.DestroyImmediate(readback);
                if (string.IsNullOrEmpty(AssetDatabase.GetAssetPath(array))) UnityEngine.Object.DestroyImmediate(array);
            }
        }

        internal static void Bind(Material material, Texture2DArray heights)
        {
            material.SetTexture("_CovenantHeightMaps", heights);
            material.SetFloat("_CovenantHeightEnabled", 1);
        }
    }
}
