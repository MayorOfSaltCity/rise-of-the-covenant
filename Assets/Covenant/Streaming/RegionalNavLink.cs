using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
namespace Covenant.Streaming {
 public sealed class RegionalNavLink:MonoBehaviour {
 [SerializeField] OffMeshLink link;[SerializeField] string destinationScene;
 void OnEnable(){SceneManager.sceneLoaded+=Loaded;SceneManager.sceneUnloaded+=Unloaded;Refresh();}
 void OnDisable(){SceneManager.sceneLoaded-=Loaded;SceneManager.sceneUnloaded-=Unloaded;if(link!=null)link.activated=false;}
 void Loaded(Scene s,LoadSceneMode mode)=>Refresh();
 void Unloaded(Scene s)=>Refresh();
 void Refresh(){if(link!=null)link.activated=!string.IsNullOrEmpty(destinationScene)&&SceneManager.GetSceneByName(destinationScene).isLoaded;}
 }
}