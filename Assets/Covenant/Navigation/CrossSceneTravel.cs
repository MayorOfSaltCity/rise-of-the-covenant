using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using Covenant.Quests;
namespace Covenant.Navigation {
 public interface ITravelStreamingGuard {bool TryLock();void Unlock();}
 public sealed class CrossSceneTravel:MonoBehaviour {
 [SerializeField] MonoBehaviour streamingGuard;
 [SerializeField] WorldMap map;[SerializeField] Transform player;[SerializeField] MonoBehaviour policy,worldClock;
 [SerializeField,Min(0)]float secondsPerCost=60;
 public bool Busy{get;private set;}public string Error{get;private set;}
 public bool Begin(string id){if(Busy||map==null||player==null||!(policy is ITravelPolicy rules)||!rules.CanTravel(map.Current,id)||!(worldClock is IAdvanceableQuestClock)||map.Find(map.Current)?.FastTravel!=true)return false;var destination=map.Find(id);if(destination==null||!destination.FastTravel||string.IsNullOrEmpty(destination.Scene)||!Application.CanStreamedLevelBeLoaded(destination.Scene))return false;var route=map.Route(map.Current,id);if(route.Length<2)return false;double elapsed=map.RouteCost(route)*secondsPerCost;if(double.IsNaN(elapsed)||double.IsInfinity(elapsed))return false;if(streamingGuard is ITravelStreamingGuard guard&&!guard.TryLock())return false;Busy=true;Error=null;StartCoroutine(GuardedTravel(id,destination.Scene,elapsed));return true;}
 IEnumerator GuardedTravel(string id,string scene,double elapsed){try{yield return Travel(id,scene,elapsed);}finally{Busy=false;(streamingGuard as ITravelStreamingGuard)?.Unlock();}}
 IEnumerator Travel(string id,string scene,double elapsed){var previous=player.gameObject.scene;var target=SceneManager.GetSceneByName(scene);bool loadedHere=!target.isLoaded;if(loadedHere){AsyncOperation op=null;try{op=SceneManager.LoadSceneAsync(scene,LoadSceneMode.Additive);}catch(Exception e){Error=e.Message;}if(op==null){Busy=false;yield break;}yield return op;target=SceneManager.GetSceneByName(scene);}TravelArrivalAnchor anchor=null;int matches=0;foreach(var root in target.GetRootGameObjects())foreach(var a in root.GetComponentsInChildren<TravelArrivalAnchor>(true))if(a.LocationId==id){anchor=a;matches++;}if(matches!=1||player==null||!map.Arrive(id)){Error="Destination anchor missing, ambiguous or inaccessible";if(loadedHere)yield return SceneManager.UnloadSceneAsync(target);Busy=false;yield break;}var controller=player.GetComponent<CharacterController>();bool enabled=controller!=null&&controller.enabled;if(enabled)controller.enabled=false;player.SetPositionAndRotation(anchor.transform.position,anchor.transform.rotation);if(enabled)controller.enabled=true;if(player.parent==null&&player.gameObject.scene.name!="DontDestroyOnLoad")SceneManager.MoveGameObjectToScene(player.gameObject,target);SceneManager.SetActiveScene(target);((IAdvanceableQuestClock)worldClock).AdvanceWorld(elapsed);Busy=false;}
 }
}