using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;
using Covenant.UI;
using System.IO;

public static class CovenantSceneAssembly
{
    const string Folder = "Assets/Scenes";
    [MenuItem("Covenant/Assemble Game Scenes")]
    public static void Assemble()
    {
        Directory.CreateDirectory(Folder);
        AssetDatabase.Refresh();
        var layout = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/Covenant/UI/Presentation/CovenantMenus.uxml");
        if (layout == null) throw new System.InvalidOperationException("Menu UXML failed to import.");
        var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(Folder + "/GamePanel.asset");
        if (panel == null)
        {
            panel = ScriptableObject.CreateInstance<PanelSettings>();
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1920,1080);
            AssetDatabase.CreateAsset(panel, Folder + "/GamePanel.asset");
        }
        foreach (var name in new[] {"MainMenu","GameWorld"})
        {
            var path = Folder + "/" + name + ".unity";
            if (File.Exists(path)) continue;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camera = new GameObject("Main Camera").AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.transform.position = new Vector3(0,5,-10);
            camera.transform.rotation = Quaternion.Euler(15,0,0);
            camera.gameObject.AddComponent<AudioListener>();
            if (name == "GameWorld")
            {
                var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
                floor.name = "Temporary test ground";
                floor.transform.localScale = new Vector3(10,1,10);
                var light = new GameObject("Sun").AddComponent<Light>();
                light.type = LightType.Directional;
                light.transform.rotation = Quaternion.Euler(45,-30,0);
            }
            var ui = new GameObject("Game Interface");
            ui.SetActive(false);
            var doc = ui.AddComponent<UIDocument>();
            doc.panelSettings = panel;
            doc.visualTreeAsset = layout;
            var menu = ui.AddComponent<MenuDocument>();
            var serialized = new SerializedObject(menu);
            serialized.FindProperty("newGameScene").stringValue = "GameWorld";
            serialized.ApplyModifiedPropertiesWithoutUndo();
            ui.AddComponent<CovenantSceneEntry>();
            ui.SetActive(true);
            EditorSceneManager.SaveScene(scene,path);
        }
        EditorBuildSettings.scenes = new[] {
            new EditorBuildSettingsScene(Folder + "/MainMenu.unity",true),
            new EditorBuildSettingsScene(Folder + "/GameWorld.unity",true)
        };
        AssetDatabase.SaveAssets();
        EditorSceneManager.OpenScene(Folder + "/MainMenu.unity");
    }
}