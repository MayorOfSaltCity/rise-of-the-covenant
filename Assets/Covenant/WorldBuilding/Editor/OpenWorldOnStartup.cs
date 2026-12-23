using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Opens the committed world once, after the editor's import/compile cycle finishes.</summary>
[InitializeOnLoad]
static class OpenWorldOnStartup
{
    const string ScenePath = "Assets/Scenes/GameWorld.unity";
    const string SessionKey = "Covenant.WorldOpened";

    static OpenWorldOnStartup()
    {
        if (Application.isBatchMode || SessionState.GetBool(SessionKey, false)) return;
        EditorApplication.update += OpenWhenIdle;
    }

    static void OpenWhenIdle()
    {
        if (EditorApplication.isUpdating || EditorApplication.isCompiling) return;
        EditorApplication.update -= OpenWhenIdle;
        if (SessionState.GetBool(SessionKey, false)) return;
        SessionState.SetBool(SessionKey, true);
        var scene = SceneManager.GetActiveScene();
        if (!EditorApplication.isPlayingOrWillChangePlaymode && scene.path == "" && !scene.isDirty &&
            File.Exists(ScenePath) && AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
            EditorSceneManager.OpenScene(ScenePath);
    }
}
