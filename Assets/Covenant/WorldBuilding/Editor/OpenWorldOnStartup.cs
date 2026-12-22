using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Opens the world scene when the editor starts on an empty untitled scene.</summary>
[InitializeOnLoad]
static class OpenWorldOnStartup
{
    const string ScenePath = "Assets/Scenes/GameWorld.unity";

    static OpenWorldOnStartup()
    {
        if (Application.isBatchMode) return;
        EditorApplication.delayCall += () =>
        {
            if (SessionState.GetBool("Covenant.WorldOpened", false)) return;
            SessionState.SetBool("Covenant.WorldOpened", true);
            var scene = SceneManager.GetActiveScene();
            if (!EditorApplication.isPlayingOrWillChangePlaymode && scene.path == "" && !scene.isDirty && File.Exists(ScenePath))
                EditorSceneManager.OpenScene(ScenePath);
        };
    }
}
