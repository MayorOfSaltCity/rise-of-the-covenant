using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using Covenant.Core;
namespace Covenant.Persistence {
 public sealed class WorldLoadCoordinator:MonoBehaviour {
 [SerializeField] WorldSaveService service;
 public bool Busy{get;private set;}public string Error{get;private set;}public float Progress{get;private set;}
 public bool Begin(string slot){if(service==null)service=WorldSaveService.Instance;if(Busy||service==null||GameLifecycle.Instance==null)return false;try{var scene=service.SceneFor(slot);if(!Application.CanStreamedLevelBeLoaded(scene))throw new InvalidOperationException("Saved scene unavailable");if(!GameLifecycle.Instance.Enter(GameMode.Loading))return false;Busy=true;Error=null;service.BeginSceneLoad();StartCoroutine(Load(scene,slot));return true;}catch(Exception e){Error=e.Message;return false;}}
 IEnumerator Load(string scene,string slot){if(SceneManager.GetActiveScene().path!=scene){var op=SceneManager.LoadSceneAsync(scene);while(!op.isDone){Progress=op.progress;yield return null;}}yield return null;bool ok=service.Load(slot);service.EndSceneLoad();Error=ok?null:service.Error;Progress=1;Busy=false;GameLifecycle.Instance.Enter(ok?GameMode.Exploration:GameMode.MainMenu);}
 }
}