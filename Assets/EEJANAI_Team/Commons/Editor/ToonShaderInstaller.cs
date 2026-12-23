using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;

namespace EEjanaiTeam
{
    public static class ToonShaderInstaller
    {
        private static ListRequest listRequest;
        private static AddRequest addRequest;

        // Package dependencies are resolved by Packages/manifest.json. Never mutate them on editor reload.
        [MenuItem("Covenant/Tools/Check or Install Unity Toon Shader")]
        public static void CheckOrInstall()
        {
            if (EditorApplication.isUpdating || EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("Wait for Unity to finish importing and compiling before checking packages.");
                return;
            }
            if (listRequest != null && !listRequest.IsCompleted || addRequest != null && !addRequest.IsCompleted) return;
            listRequest = Client.List();
            EditorApplication.update += CheckForToonShader;
        }

        private static void CheckForToonShader()
        {
            if (!listRequest.IsCompleted) return;

            EditorApplication.update -= CheckForToonShader;

            if (listRequest.Status != StatusCode.Success)
            {
                Debug.LogError("Could not query Unity packages: " + listRequest.Error?.message);
                return;
            }
            bool isToonShaderInstalled = false;
            foreach (var package in listRequest.Result)
            {
                if (package.name == "com.unity.toonshader")
                {
                    isToonShaderInstalled = true;
                    break;
                }
            }

            if (!isToonShaderInstalled)
            {
                if (!EditorUtility.DisplayDialog("Unity Toon Shader", "Install the manifest's Toon Shader package?", "Install", "Cancel")) return;
                Debug.Log("Installing Unity Toon Shader (0.11.0-preview)...");
                addRequest = Client.Add("com.unity.toonshader@0.11.0-preview");
                EditorApplication.update += InstallToonShader;
            }
        }

        private static void InstallToonShader()
        {
            if (!addRequest.IsCompleted) return;

            EditorApplication.update -= InstallToonShader;

            if (addRequest.Status == StatusCode.Success)
            {
                Debug.Log("Unity Toon Shader installed successfully.");
            }
            else
            {
                Debug.LogError("Failed to install Unity Toon Shader: " + addRequest.Error.message);
            }
        }
    }

}