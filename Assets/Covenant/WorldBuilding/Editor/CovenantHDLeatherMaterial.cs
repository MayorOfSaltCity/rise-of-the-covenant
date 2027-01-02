using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Covenant.WorldBuilding
{
    internal static class CovenantHDLeatherMaterial
    {
        const string Prefix = "Assets/World/Textures/HD/brown_leather/brown_leather";
        const string Folder = "Assets/World/Generated/HDMaterials";
        [MenuItem("Covenant/World/Create HD Leather Material")]
        public static void Create()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play mode first.");
            var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(Prefix+"_albedo_4k.jpg");
            var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(Prefix+"_nor_gl_4k.exr");
            var roughness = AssetDatabase.LoadAssetAtPath<Texture2D>(Prefix+"_rough_4k.jpg");
            var height = AssetDatabase.LoadAssetAtPath<Texture2D>(Prefix+"_disp_4k.png");
            var shader = Shader.Find("Standard");
            if (!albedo || !normal || !roughness || !height || !shader)
                throw new InvalidOperationException("Indexed leather maps or Standard shader missing.");
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/World/Generated","HDMaterials");
            var packed = Pack(roughness);
            string path = Folder+"/brown_leather.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material,path);
            }
            Undo.RecordObject(material,"Configure HD leather");
            material.shader=shader;
            material.SetColor("_Color",Color.white);
            material.SetTexture("_MainTex",albedo);
            material.SetTexture("_BumpMap",normal);
            material.SetFloat("_BumpScale",.8f);
            material.SetTexture("_MetallicGlossMap",packed);
            material.SetFloat("_Metallic",0);
            material.SetFloat("_Glossiness",1);
            material.SetFloat("_GlossMapScale",1);
            material.SetFloat("_SmoothnessTextureChannel",0);
            material.DisableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            material.EnableKeyword("_METALLICGLOSSMAP");
            material.EnableKeyword("_NORMALMAP");
            material.SetTexture("_ParallaxMap",height);
            material.SetFloat("_Parallax",.005f);
            material.EnableKeyword("_PARALLAXMAP");
            material.enableInstancing=true;
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssets();
            Selection.activeObject=material;
            Debug.Log("Created reusable HD leather material; no existing renderer assignments changed.");
        }
        static Texture2D Pack(Texture2D roughness)
        {
            const int size=2048;
            string path=Folder+"/brown_leather_metallic_smoothness.png";
            var previous=RenderTexture.active;
            var rt=RenderTexture.GetTemporary(size,size,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);
            var image=new Texture2D(size,size,TextureFormat.RGBA32,false,true);
            try
            {
                Graphics.Blit(roughness,rt);
                RenderTexture.active=rt;
                image.ReadPixels(new Rect(0,0,size,size),0,0);
                var pixels=image.GetPixels32();
                for(int i=0;i<pixels.Length;i++) pixels[i]=new Color32(0,0,0,(byte)(255-pixels[i].r));
                image.SetPixels32(pixels);
                image.Apply();
                File.WriteAllBytes(path,image.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active=previous;
                RenderTexture.ReleaseTemporary(rt);
                UnityEngine.Object.DestroyImmediate(image);
            }
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);
            importer.sRGBTexture=false;
            importer.alphaSource=TextureImporterAlphaSource.FromInput;
            importer.mipmapEnabled=true;
            importer.wrapMode=TextureWrapMode.Repeat;
            importer.maxTextureSize=size;
            importer.anisoLevel=8;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
