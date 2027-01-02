using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Covenant.WorldBuilding
{
    /// <summary>Configure rendering only, using the existing settlement layout and authored occluders.</summary>
    internal static class CovenantWorldCulling
    {
        const string ScenePath="Assets/Scenes/GameWorld.unity";
        const string AreaRoot="Covenant settlement occlusion volumes";
        const string BuildingPath="Assets/World/Generated/Buildings/";

        [MenuItem("Covenant/World/Enable Rendering Culling")]
        static void Enable()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Stop Play mode before baking occlusion.");
            CovenantPrefabLibraryAudit.RequireIdle();
            Scene scene=SceneManager.GetActiveScene();
            if(scene.path!=ScenePath)
                throw new InvalidOperationException("Open the existing GameWorld scene first.");
            var world=scene.GetRootGameObjects().SingleOrDefault(g=>g.name=="Trivium World");
            if(world==null)throw new InvalidOperationException("The existing world root is missing.");

            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            string backup=Path.Combine("Logs","WorldCulling",DateTime.UtcNow.ToString("yyyyMMdd-HHmmssfff"));
            Directory.CreateDirectory(backup);
            File.Copy(scene.path,Path.Combine(backup,"GameWorld.before.unity"),true);

            // Unity already performs frustum culling. Occlusion additionally requires baked static geometry.
            foreach(var camera in scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Camera>(true)))
                if(camera.CompareTag("MainCamera"))
                {
                    Undo.RecordObject(camera,"Enable camera occlusion");
                    camera.useOcclusionCulling=true;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(camera);
                    EditorUtility.SetDirty(camera);
                }

            // Use only bounded settlement view volumes, not a single volume over the entire wilderness.
            var previous=world.transform.Find(AreaRoot);
            if(previous!=null)Undo.DestroyObjectImmediate(previous.gameObject);
            var volumes=new GameObject(AreaRoot);
            Undo.RegisterCreatedObjectUndo(volumes,"Create settlement occlusion volumes");
            volumes.transform.SetParent(world.transform,false);
            int areas=0,props=0,occluders=0,occludees=0;
            foreach(Transform civilisation in world.transform)
            {
                if(!civilisation.name.StartsWith("C0",StringComparison.Ordinal))continue;
                foreach(Transform settlement in civilisation)
                {
                    bool found=false;Bounds bounds=default;
                    foreach(Transform building in settlement)
                    {
                        string path=PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(building.gameObject);
                        if(string.IsNullOrEmpty(path)||!path.StartsWith(BuildingPath,StringComparison.Ordinal))continue;
                        bool interior=building.GetComponent<BuildingInterior>()!=null;
                        foreach(var renderer in building.GetComponentsInChildren<MeshRenderer>(true))
                        {
                            if(!StaticMesh(renderer))continue;
                            if(!found){bounds=renderer.bounds;found=true;}else bounds.Encapsulate(renderer.bounds);
                            var flags=GameObjectUtility.GetStaticEditorFlags(renderer.gameObject);
                            // Respect existing architecture's approved occluders. Never turn glass,
                            // cloth or an enterable building into a solid occlusion hull.
                            var next=flags|StaticEditorFlags.OccludeeStatic;
                            if(interior||renderer.sharedMaterials.Any(m=>m==null||m.renderQueue>=2450))
                                next&=~StaticEditorFlags.OccluderStatic;
                            SetFlags(renderer.gameObject,flags,next);
                            if((next&StaticEditorFlags.OccluderStatic)!=0)occluders++;
                            occludees++;
                        }
                    }
                    if(found)
                    {
                        var go=new GameObject(settlement.name+" occlusion");
                        Undo.RegisterCreatedObjectUndo(go,"Create settlement occlusion volume");
                        go.transform.SetParent(volumes.transform,false);
                        // Bounds are world-aligned. The volume is world-aligned and padded for streets,
                        // entrances, upstairs cameras and approaching the settlement.
                        go.transform.SetPositionAndRotation(bounds.center,Quaternion.identity);
                        go.transform.localScale=new Vector3(1f/go.transform.parent.lossyScale.x,
                            1f/go.transform.parent.lossyScale.y,1f/go.transform.parent.lossyScale.z);
                        var area=go.AddComponent<OcclusionArea>();
                        area.center=Vector3.zero;
                        area.size=bounds.size+new Vector3(36f,22f,36f);
                        // Current Unity versions use OcclusionArea itself as the view volume.
                        areas++;
                    }

                    // Only generated decorative props, not NPCs, interactive buildings, trees or crops.
                    var propRoot=settlement.Find("Settlement dressing (generated)/Props");
                    if(propRoot==null)continue;
                    foreach(Transform prop in propRoot)
                    {
                        if(prop.GetComponentInParent<LODGroup>()!=null||prop.GetComponentInChildren<LODGroup>(true)!=null||
                            prop.GetComponentInChildren<Animator>(true)!=null||prop.GetComponentsInChildren<Rigidbody>(true).Any(r=>!r.isKinematic))
                            continue;
                        var renderers=prop.GetComponentsInChildren<MeshRenderer>(true).Where(StaticMesh).ToArray();
                        if(renderers.Length==0)continue;
                        var lod=Undo.AddComponent<LODGroup>(prop.gameObject);
                        lod.fadeMode=LODFadeMode.None;
                        lod.SetLODs(new[]{new LOD(.009f,renderers.Cast<Renderer>().ToArray())});
                        lod.RecalculateBounds();
                        foreach(var renderer in renderers)
                        {
                            var flags=GameObjectUtility.GetStaticEditorFlags(renderer.gameObject);
                            SetFlags(renderer.gameObject,flags,(flags|StaticEditorFlags.OccludeeStatic)&~StaticEditorFlags.OccluderStatic);
                        }
                        props++;
                    }
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            if(!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("Unable to save culling configuration. Backup: "+backup);
            if(areas==0||occluders==0)
            {
                Debug.LogWarning($"Culling enabled, but no eligible settlement occlusion volumes or approved opaque occluders were found (areas={areas}, occluders={occluders}). Frustum/LOD/distance culling remains active; no occlusion bake was attempted.");
                return;
            }

            // Baking writes scene-specific OcclusionCullingData, not new geometry.
            // Keep the existing bake settings and all authored static flags apart from the explicit safety filters.
            if(!StaticOcclusionCulling.Compute())
                throw new InvalidOperationException("Unity occlusion bake did not complete. Existing scene backup: "+backup);
            EditorSceneManager.MarkSceneDirty(scene);
            if(!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("Unable to save the occlusion bake. Backup: "+backup);
            AssetDatabase.SaveAssets();
            Debug.Log($"COVENANT_RENDER_CULLING_ENABLED: {areas} settlement volumes, {occluders} approved occluders, {occludees} building occludees, {props} new prop LODs. Backup: {backup}");
        }

        static bool StaticMesh(MeshRenderer renderer)
        {
            if(renderer==null||!renderer.enabled||!renderer.gameObject.activeInHierarchy||
                renderer.GetComponentInParent<Animator>()!=null)return false;
            var body=renderer.GetComponentInParent<Rigidbody>();
            if(body!=null&&!body.isKinematic)return false;
            var filter=renderer.GetComponent<MeshFilter>();
            return filter!=null&&filter.sharedMesh!=null;
        }

        static void SetFlags(GameObject go,StaticEditorFlags oldFlags,StaticEditorFlags newFlags)
        {
            if(oldFlags==newFlags)return;
            Undo.RecordObject(go,"Configure safe occlusion flags");
            GameObjectUtility.SetStaticEditorFlags(go,newFlags);
            PrefabUtility.RecordPrefabInstancePropertyModifications(go);
            EditorUtility.SetDirty(go);
        }
    }
}
