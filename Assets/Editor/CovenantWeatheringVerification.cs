using System;
using System.IO;
using System.Linq;
using Covenant.Weathering;
using Covenant.WorldBuilding;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class CovenantWeatheringVerification
{
    const string WorldScene = "Assets/Scenes/GameWorld.unity";
    const string Generated = "Assets/World/Generated";
    static readonly string[] ShaderResources = {
        "CovenantBuildingWear", "CovenantGroundWear", "CovenantDebris", "CovenantVineLeaves"
    };
    static readonly string[] ExpectedMaterials = {
        "ashlar","basalt","sandstone","marble","brick","ruinstone","cobble","plaster",
        "whitewash","ochre","timber","darktimber","charred","slate","blueslate",
        "terracotta","greentile","thatch"
    };

    // Called by the local PowerShell gate. The receipt is written only on success.
    public static void VerifyAndBake()
    {
        try
        {
            string receipt = Argument("-covenantReceipt");
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                throw new InvalidOperationException("Use a graphics-enabled Unity run; -nographics cannot verify shader support.");
            foreach (string key in ShaderResources)
            {
                string path = "Assets/Covenant/Weathering/Resources/" + key + ".shader";
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                Shader shader = Resources.Load<Shader>(key);
                Require(shader != null, "Missing shader: " + key);
                Require(shader.isSupported, "Unsupported shader: " + key);
                Require(!ShaderUtil.ShaderHasError(shader), "Shader compile error: " + key);
            }

            foreach (var item in new[] {
                "Assets/Resources/Covenant/WorldSky.shader", "Assets/Covenant/Weathering/Resources/CovenantGrassBlades.shader" })
            {
                AssetDatabase.ImportAsset(item, ImportAssetOptions.ForceSynchronousImport);
                var shader=AssetDatabase.LoadAssetAtPath<Shader>(item);
                Require(shader!=null && shader.isSupported && !ShaderUtil.ShaderHasError(shader), "Lighting shader failed: "+item);
            }
            Require(PlayerSettings.colorSpace == ColorSpace.Linear, "World rendering must use Linear colour space.");
            var scene = EditorSceneManager.OpenScene(WorldScene, OpenSceneMode.Single);
            var world = scene.GetRootGameObjects().SingleOrDefault(g => g.name == "Trivium World");
            Require(world != null, "Assembled Trivium World root missing.");
            Require(world.GetComponentsInChildren<Terrain>(true).Length == 24, "Expected 24 terrain tiles.");
            Require(world.transform.Find("C01 Ember hearth-clans/Hearthspire (Ember city)") != null, "Hearthspire is missing.");
            var buildingShader = Resources.Load<Shader>("CovenantBuildingWear");

            // Keep asset GUIDs and current scene unchanged; only update weathering assets.
            var paving = AssetDatabase.LoadAssetAtPath<TerrainLayer>(Generated + "/Layers/paving.terrainlayer");
            Require(paving != null && paving.diffuseTexture != null && paving.normalMapTexture != null,
                "Expected paving layer or its original textures are missing.");
            var originalLayerGuid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(paving));
            var originalAlbedoGuid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(paving.diffuseTexture));
            var originalNormalGuid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(paving.normalMapTexture));
            foreach (string name in ExpectedMaterials)
            {
                var material = AssetDatabase.LoadAssetAtPath<Material>(Generated+"/Materials/"+name+".mat");
                Require(material != null && WorldWearPolicy.EligibleMaterial(material.name), "Missing eligible material: " + name);
                Require(material.GetTexture("_MainTex") != null && material.GetTexture("_BumpMap") != null,
                    "Original texture references missing: " + name);
            }

            WorldTextures.ApplySurfaceWeathering();
            foreach (string name in ExpectedMaterials)
            {
                var material = AssetDatabase.LoadAssetAtPath<Material>(Generated+"/Materials/"+name+".mat");
                Require(material != null && material.shader == buildingShader, "Weathering shader not assigned: " + name);
                Require(material.GetTexture("_MainTex") != null && material.GetTexture("_BumpMap") != null,
                    "Weathering lost original texture references: " + name);
                Require(material.GetTexture("_SurfaceMask") != null && material.GetFloat("_UseSurfaceMask") == 1, "Missing packed physical maps: " + name);
                Require(material.GetTexture("_MainTex").width == WorldTextures.PhysicalSize && material.GetTexture("_BumpMap").width == WorldTextures.PhysicalSize && material.GetTexture("_SurfaceMask").width == WorldTextures.PhysicalSize, "Incorrect physical texture size: " + name);
                var maskImporter = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(material.GetTexture("_SurfaceMask"))) as TextureImporter;
                Require(maskImporter != null && !maskImporter.sRGBTexture, "Packed surface map must be linear: " + name);
                bool wall = new[] {"ashlar","basalt","sandstone","marble","brick","ruinstone"}.Contains(name);
                Require(material.HasProperty("_WallMasonry") && Mathf.Approximately(material.GetFloat("_WallMasonry"),wall?1f:0f),
                    "Wrong wall material response: " + name);
                bool plaster = new[] {"plaster","whitewash","ochre"}.Contains(name);
                Require(material.HasProperty("_WallPlaster") && Mathf.Approximately(material.GetFloat("_WallPlaster"),plaster?1f:0f),
                    "Wrong plaster material response: " + name);
                if(plaster)
                {
                    Require(maskImporter.alphaSource == TextureImporterAlphaSource.FromInput && !maskImporter.alphaIsTransparency,
                        "Plaster porosity must remain an independent linear mask: " + name);
                    var rawPlaster=new Texture2D(2,2,TextureFormat.RGBA32,false,true);
                    try
                    {
                        Require(rawPlaster.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(material.GetTexture("_SurfaceMask")))),
                            "Cannot read plaster physical map: " + name);
                        var pixelData=rawPlaster.GetPixels32();
                        Require(pixelData.Max(p=>p.a)-pixelData.Min(p=>p.a)>30,"Plaster absorption must vary: " + name);
                    }
                    finally { UnityEngine.Object.DestroyImmediate(rawPlaster); }
                }
                if(wall)
                {
                    Require(maskImporter.alphaSource == TextureImporterAlphaSource.FromInput && !maskImporter.alphaIsTransparency,
                        "Wall moss coverage must remain an independent linear mask: " + name);
                    var rawWall=new Texture2D(2,2,TextureFormat.RGBA32,false,true);
                    try
                    {
                        Require(rawWall.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(material.GetTexture("_SurfaceMask")))),
                            "Cannot read wall physical map: " + name);
                        var pixels=rawWall.GetPixels32();
                        Require(pixels.Min(p=>p.a)<5 && pixels.Max(p=>p.a)>50,
                            "Wall map must distinguish bare stone from moss: " + name);
                    }
                    finally { UnityEngine.Object.DestroyImmediate(rawWall); }
                }
                foreach (string property in new[] {"_Grime","_Moss","_Vines","_Roughness","_MicroStrength"})
                    Require(material.HasProperty(property), "Weathering property missing: " + name + "/" + property);
            }

            paving = AssetDatabase.LoadAssetAtPath<TerrainLayer>(Generated + "/Layers/paving.terrainlayer");
            Require(paving != null && paving.diffuseTexture != null && paving.normalMapTexture != null, "Paving bake failed.");
            Require(originalLayerGuid == AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(paving)), "Paving layer GUID changed.");
            Require(originalAlbedoGuid == AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(paving.diffuseTexture)), "Paving albedo GUID changed.");
            Require(originalNormalGuid == AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(paving.normalMapTexture)), "Paving normal GUID changed.");
            Require(paving.diffuseTexture.width == WorldTextures.PhysicalSize && paving.diffuseTexture.height == WorldTextures.PhysicalSize, "Paving texture has unexpected dimensions.");
            Require(paving.smoothnessSource == TerrainLayerSmoothnessSource.DiffuseAlphaChannel && paving.metallic == 0,
                "Paving must use per-pixel dielectric smoothness, not a uniform surface.");
            var pavementImporter = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(paving.diffuseTexture)) as TextureImporter;
            Require(pavementImporter != null && pavementImporter.alphaSource == TextureImporterAlphaSource.FromInput &&
                !pavementImporter.alphaIsTransparency, "Paving smoothness alpha is lost or treated as transparency.");
            // Inspect the source PNG without changing the runtime texture's read/write setting.
            var raw = new Texture2D(2,2,TextureFormat.RGBA32,false);
            try
            {
                Require(raw.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(paving.diffuseTexture))),"Cannot read paving source.");
                var pixels=raw.GetPixels32();
                Require(pixels.Min(p=>p.a)<80 && pixels.Max(p=>p.a)>120,
                    "Paving smoothness must vary measurably between material regions.");
            }
            finally { UnityEngine.Object.DestroyImmediate(raw); }
            Require(!scene.isDirty, "Unexpected scene modification. Scene has not been saved.");
            AssetDatabase.SaveAssets();
            Directory.CreateDirectory(Path.GetDirectoryName(receipt));
            File.WriteAllText(receipt, "COVENANT_WEATHERING_VERIFIED\n" + Application.unityVersion + "\n");
            Debug.Log("COVENANT_WEATHERING_VERIFIED");
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            EditorApplication.Exit(1);
        }
    }

    // Interactive review deliberately does not save or rebuild the world scene.
    public static void OpenForReview()
    {
        EditorSceneManager.OpenScene(WorldScene, OpenSceneMode.Single);
    }

    static string Argument(string name)
    {
        string[] args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, name);
        if (i < 0 || i + 1 >= args.Length || string.IsNullOrWhiteSpace(args[i+1]))
            throw new ArgumentException("Missing command-line argument " + name);
        return Path.GetFullPath(args[i+1]);
    }

    static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
