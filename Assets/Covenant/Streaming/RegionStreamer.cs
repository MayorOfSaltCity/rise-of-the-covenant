using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace Covenant.Streaming {
 public sealed class RegionStreamer:MonoBehaviour,Covenant.Navigation.ITravelStreamingGuard {
 [SerializeField] Transform player;[SerializeField] RegionDefinition[] regions;[SerializeField,Min(1)]int maxLoaded=4;[SerializeField,Min(.1f)]float interval=.5f;
 readonly HashSet<string> owned=new HashSet<string>();bool busy;float next;bool memoryPressure;Vector3 previous,velocity;bool sampled;float sampledAt;
 [SerializeField,Min(0)]float predictionSeconds=2;
 readonly Dictionary<string,float> retryAfter=new Dictionary<string,float>();
 public string Error{get;private set;}
 public static float PredictedDistance(Bounds bounds,Vector3 position,Vector3 velocity,float seconds)=>Mathf.Sqrt(Mathf.Min(bounds.SqrDistance(position),bounds.SqrDistance(position+velocity*Mathf.Max(0,seconds))));
 void OnEnable(){Application.lowMemory+=LowMemory;}
 void OnDisable(){Application.lowMemory-=LowMemory;}
 void LowMemory(){memoryPressure=true;next=0;}
 public event Action<string,bool> RegionChanged;
 public bool Busy=>busy;
 public bool IsRegionLoaded(string id){foreach(var r in regions??Array.Empty<RegionDefinition>())if(r!=null&&r.Id==id)return SceneManager.GetSceneByName(r.Scene).isLoaded;return false;}
 public void Adopt(string scene){foreach(var r in regions??Array.Empty<RegionDefinition>())if(r!=null&&r.Scene==scene&&SceneManager.GetSceneByName(scene).isLoaded){owned.Add(scene);return;}}
 int budgetCap=int.MaxValue; public void SetRegionBudget(int cap){budgetCap=Mathf.Max(1,cap);next=0;}
 bool travelLocked;
 public bool TryLock(){if(busy||travelLocked)return false;travelLocked=true;return true;}
 public void Unlock(){foreach(var r in regions??Array.Empty<RegionDefinition>())if(r!=null)Adopt(r.Scene);travelLocked=false;sampled=false;velocity=Vector3.zero;next=0;}
 public string CurrentRegion{get;private set;}
 public event Action<string> CurrentRegionChanged;
 void UpdateRegion(){foreach(var r in regions??Array.Empty<RegionDefinition>()){if(r==null||!r.WorldBounds.Contains(player.position))continue;if(CurrentRegion!=r.Id){CurrentRegion=r.Id;CurrentRegionChanged?.Invoke(r.Id);}return;}}
 void Update(){if(busy||travelLocked||player==null||Time.unscaledTime<next)return;UpdateRegion();float now=Time.unscaledTime;if(sampled&&now>sampledAt)velocity=(player.position-previous)/(now-sampledAt);previous=player.position;sampledAt=now;sampled=true;next=now+interval;StartCoroutine(Reconcile());}
 IEnumerator Reconcile(){busy=true;try{var candidates=new List<RegionDefinition>();foreach(var r in regions??Array.Empty<RegionDefinition>()){if(r==null||string.IsNullOrEmpty(r.Scene)||!Application.CanStreamedLevelBeLoaded(r.Scene))continue;float distance=PredictedDistance(r.WorldBounds,player.position,velocity,predictionSeconds);bool loaded=SceneManager.GetSceneByName(r.Scene).isLoaded;if(distance<=(loaded?Mathf.Max(r.PreloadDistance,r.UnloadDistance):r.PreloadDistance))candidates.Add(r);}
 candidates.Sort((a,b)=>a.WorldBounds.SqrDistance(player.position).CompareTo(b.WorldBounds.SqrDistance(player.position)));var desired=new HashSet<string>();foreach(var r in candidates){if(desired.Count>=(memoryPressure?1:Mathf.Min(budgetCap,Mathf.Max(1,maxLoaded))))break;desired.Add(r.Scene);}
 foreach(var scene in new List<string>(owned)){if(desired.Contains(scene))continue;var s=SceneManager.GetSceneByName(scene);if(s.isLoaded){if(s==SceneManager.GetActiveScene())continue;var op=SceneManager.UnloadSceneAsync(s);if(op==null)continue;yield return op;}owned.Remove(scene);RegionChanged?.Invoke(scene,false);}
 foreach(var r in candidates){if(!desired.Contains(r.Scene)||SceneManager.GetSceneByName(r.Scene).isLoaded)continue;if(retryAfter.TryGetValue(r.Scene,out var retry)&&Time.unscaledTime<retry)continue;AsyncOperation op=null;try{op=SceneManager.LoadSceneAsync(r.Scene,LoadSceneMode.Additive);}catch(Exception e){Error=e.Message;}if(op==null){retryAfter[r.Scene]=Time.unscaledTime+5;continue;}yield return op;if(SceneManager.GetSceneByName(r.Scene).isLoaded){owned.Add(r.Scene);retryAfter.Remove(r.Scene);Error=null;RegionChanged?.Invoke(r.Scene,true);}else{Error="Region failed to load: "+r.Scene;retryAfter[r.Scene]=Time.unscaledTime+5;}}
 if(memoryPressure){yield return Resources.UnloadUnusedAssets();memoryPressure=false;}
 }finally{busy=false;}}
 }
}