using System;
using Covenant.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Covenant.WorldBuilding
{
    internal static class CovenantGroundAnchors
    {
        [MenuItem("Covenant/World/Refresh Spawn and Camera Heights")]
        public static void Refresh()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play mode first.");
            CovenantPrefabLibraryAudit.RequireIdle();
            var scene = SceneManager.GetActiveScene();
            if (scene.path != "Assets/Scenes/GameWorld.unity") throw new InvalidOperationException("Open GameWorld first.");
            int actors = 0, cameras = 0;
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var member in root.GetComponentsInChildren<PopulationMember>(true))
                {
                    var at = member.transform.position;
                    if (!TerrainGrounding.TryHeight(at, out float height) || at.y >= height + .12f) continue;
                    Undo.RecordObject(member.transform, "Refresh population ground height");
                    TerrainGrounding.PlaceActor(member.transform, at, member.transform.rotation);
                    EditorUtility.SetDirty(member.transform); actors++;
                }
                foreach (var camera in root.GetComponentsInChildren<Camera>(true))
                {
                    if (!camera.CompareTag("MainCamera")) continue;
                    var point = TerrainGrounding.AboveGround(camera.transform.position, 3.2f);
                    if (point == camera.transform.position) continue;
                    Undo.RecordObject(camera.transform, "Refresh camera ground height");
                    camera.transform.position = point; EditorUtility.SetDirty(camera.transform); cameras++;
                }
            }
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log($"Refreshed terrain-relative anchors: {actors} population bodies, {cameras} main cameras. Save GameWorld.");
        }
    }
}
