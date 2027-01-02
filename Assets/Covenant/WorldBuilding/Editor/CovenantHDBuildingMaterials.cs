using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Covenant.Weathering;

namespace Covenant.WorldBuilding
{
    internal static class CovenantHDBuildingMaterials
    {
        const string Root = "Assets/World/Textures/HD/";
        const string Generated = "Assets/World/Generated/";
        static readonly Dictionary<string,string> Sets = new Dictionary<string,string>
        {
            {"ashlar","rock_wall_13"}, {"basalt","rock_wall_16"},
            {"ruinstone","rustic_stone_wall_02"}, {"cobble","cobblestone_floor_09"},
            {"sandstone","rock_wall_17"}, {"slate","dark_rock"}, {"blueslate","dark_rock_02"},
            {"thatch","thatch_roof_angled"}
        };
        sealed class Surface
        {
            public Material material;
            public Texture2D color, normal, height, roughness;
            public string key;
        }
        [MenuItem("Covenant/World/Apply HD Building Materials")]
        public static void Apply() => ApplySets(Sets);

        [MenuItem("Covenant/World/Roof Materials/Angled Thatch")]
        static void AngledThatch() => ApplyRoof("thatch_roof_angled");
        [MenuItem("Covenant/World/Roof Materials/Reed 03")]
        static void Reed03() => ApplyRoof("reed_roof_03");
        [MenuItem("Covenant/World/Roof Materials/Reed 04")]
        static void Reed04() => ApplyRoof("reed_roof_04");

        static void ApplyRoof(string set) => ApplySets(new Dictionary<string,string> { {"thatch",set} });

        static void ApplySets(Dictionary<string,string> assignments)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play mode first.");
            CovenantPrefabLibraryAudit.RequireIdle();
            var shader = Resources.Load<Shader>("CovenantBuildingWear");
            if (!shader || !shader.isSupported || ShaderUtil.ShaderHasError(shader))
                throw new InvalidOperationException("Building weather shader unavailable.");
            var surfaces = new List<Surface>();
            foreach (var pair in assignments)
            {
                var material = AssetDatabase.LoadAssetAtPath<Material>(Generated + "Materials/" + pair.Key + ".mat");
                if (!material) { Debug.LogWarning("Missing building material: " + pair.Key); continue; }
                string prefix = Root + pair.Value + "/" + pair.Value;
                var surface = new Surface {
                    key = pair.Key, material = material,
                    color = AssetDatabase.LoadAssetAtPath<Texture2D>(prefix + "_diff_4k.jpg"),
                    normal = AssetDatabase.LoadAssetAtPath<Texture2D>(prefix + "_nor_gl_4k.exr"),
                    height = AssetDatabase.LoadAssetAtPath<Texture2D>(prefix + "_disp_4k.png"),
                    roughness = AssetDatabase.LoadAssetAtPath<Texture2D>(prefix + "_rough_4k.exr")
                };
                if (!surface.roughness) surface.roughness = AssetDatabase.LoadAssetAtPath<Texture2D>(prefix + "_rough_4k.jpg");
                if (!surface.color || !surface.normal || !surface.height || !surface.roughness)
                    throw new InvalidOperationException("Missing indexed building maps: " + prefix);
                surfaces.Add(surface);
            }
            if (surfaces.Count == 0) throw new InvalidOperationException("No matching generated materials.");
            if (!EditorUtility.DisplayDialog("HD building materials", "Replace maps on " + surfaces.Count + " shared materials? Geometry and material slots remain unchanged.", "Apply", "Cancel")) return;
            foreach (var s in surfaces)
            {
                var mask = Pack(s);
                Undo.RecordObject(s.material, "Apply HD building materials");
                if (!WorldWearPolicy.Configure(s.material, shader)) continue;
                s.material.SetTexture("_MainTex", s.color);
                s.material.SetTexture("_BumpMap", s.normal);
                s.material.SetTextureScale("_BumpMap", s.material.GetTextureScale("_MainTex"));
                s.material.SetTexture("_SurfaceMask", mask);
                s.material.SetFloat("_UseSurfaceMask", 1);
                s.material.EnableKeyword("_NORMALMAP");
                EditorUtility.SetDirty(s.material);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("HD building maps applied. Existing timber, plaster, brick, marble, glass and other unmatched materials retained.");
        }

        static Texture2D Pack(Surface s)
        {
            const int size = 2048;
            string folder = Generated + "HDMaterialMasks";
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(Generated.TrimEnd('/'), "HDMaterialMasks");
            string path = folder + "/" + s.key + "_" + s.height.name.Replace("_disp_4k", "") + "/" + s.key + "_pbr.png";
            string variantFolder = Path.GetDirectoryName(path).Replace('\\', '/');
            if (!AssetDatabase.IsValidFolder(variantFolder)) AssetDatabase.CreateFolder(folder, Path.GetFileName(variantFolder));
            var previous = RenderTexture.active;
            var rt = RenderTexture.GetTemporary(size,size,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);
            var image = new Texture2D(size,size,TextureFormat.RGBA32,false,true);
            try
            {
                Graphics.Blit(s.height,rt);
                RenderTexture.active = rt;
                image.ReadPixels(new Rect(0,0,size,size),0,0);
                var height = image.GetPixels32();
                Graphics.Blit(s.roughness,rt);
                image.ReadPixels(new Rect(0,0,size,size),0,0);
                var rough = image.GetPixels32();
                // Building wear contract differs from terrain: roughness, AO, height, local moss.
                for (int i=0;i<rough.Length;i++) rough[i] = new Color32(rough[i].r,255,height[i].r,0);
                image.SetPixels32(rough);
                image.Apply();
                File.WriteAllBytes(path,image.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);
                UnityEngine.Object.DestroyImmediate(image);
            }
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.sRGBTexture=false;
            importer.alphaSource=TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency=false;
            importer.mipmapEnabled=true;
            importer.maxTextureSize=size;
            importer.wrapMode=TextureWrapMode.Repeat;
            importer.anisoLevel=8;
            importer.textureCompression=TextureImporterCompression.Compressed;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
