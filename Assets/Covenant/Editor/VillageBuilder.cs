using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace Covenant.Editor
{
 public static class VillageBuilder
 {
  [MenuItem("Covenant/Create Test Village")]
  public static void Create()
  {
   var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
   var ground=GameObject.CreatePrimitive(PrimitiveType.Plane); ground.name="Village ground";ground.transform.localScale=new Vector3(4,1,4);
   for(int i=0;i<6;i++){var house=GameObject.CreatePrimitive(PrimitiveType.Cube);house.name="House "+i;house.transform.position=new Vector3((i%3-1)*8,1.5f,i/3*12-6);house.transform.localScale=new Vector3(4,3,4);}
   var camera=new GameObject("Main Camera");camera.tag="MainCamera";camera.AddComponent<Camera>();camera.transform.position=new Vector3(0,22,-24);camera.transform.rotation=Quaternion.Euler(40,0,0);
   var light=new GameObject("Sun").AddComponent<Light>();light.type=LightType.Directional;light.transform.rotation=Quaternion.Euler(50,-30,0);
   new GameObject("World").AddComponent<Covenant.UnityHost.VillageHost>();
   System.IO.Directory.CreateDirectory("Assets/Scenes");
   EditorSceneManager.SaveScene(scene,"Assets/Scenes/TestVillage.unity");
   EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene("Assets/Scenes/TestVillage.unity",true)};
  }
 }
}