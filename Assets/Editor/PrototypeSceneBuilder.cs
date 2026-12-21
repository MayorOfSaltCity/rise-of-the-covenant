using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Covenant.Editor
{
    public static class PrototypeSceneBuilder
    {
        private const string Path = "Assets/Scenes/Prototype.unity";

        [MenuItem("Tools/Rise of the Covenant/Open or Create Prototype Scene")]
        public static void OpenOrCreate()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (File.Exists(Path))
            {
                EditorSceneManager.OpenScene(Path);
                return;
            }
            Directory.CreateDirectory("Assets/Scenes");
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("Covenant prototype").AddComponent<CovenantPrototype>();
            if (!EditorSceneManager.SaveScene(scene, Path))
                throw new System.InvalidOperationException("Prototype scene could not be saved.");
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Path, true) };
            AssetDatabase.Refresh();
        }
    }
}
