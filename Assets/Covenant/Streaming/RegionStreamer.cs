using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace Covenant.Streaming {
 public sealed class RegionStreamer:MonoBehaviour {
 [SerializeField] Transform player;[SerializeField] RegionDefinition[] regions;[SerializeField,Min(1)]int maxLoaded=4;[SerializeField,Min(.1f)]float interval=.5f;
 readonly HashSet<string> owned=new HashSet<string>();bool busy;float next;bool memoryPressure;
 void OnEnable(){Application.lowMemory+=LowMemory;}
 void OnDisable(){Application.lowMemory-=LowMemory;}
 void LowMemory(){memoryPressure=true;next=0;}
 public event Action<string,bool> RegionChanged;
 public bool Busy=>busy;
 void Update(){if(busy||player==null||Time.unscaledTime<next)return;next=Time.unscaledTime+interval;StartCoroutine(Reconcile());}
 IEnumerator Reconcile(){busy=true;try{var candidates=new List<RegionDefinition>();foreach(var r in regions??Array.Empty<RegionDefinition>()){if(r==null||string.IsNullOrEmpty(r.Scene)||!Application.CanStreamedLevelBeLoaded(r.Scene))continue;float distance=Mathf.Sqrt(r.WorldBounds.SqrDistance(player.position));bool loaded=SceneManager.GetSceneByName(r.Scene).isLoaded;if(distance<=(loaded?Mathf.Max(r.PreloadDistance,r.UnloadDistance):r.PreloadDistance))candidates.Add(r);}
 candidates.Sort((a,b)=>a.WorldBounds.SqrDistance(player.position).CompareTo(b.WorldBounds.SqrDistance(player.position)));var desired=new HashSet<string>();foreach(var r in candidates){if(desired.Count>=(memoryPressure?1:Mathf.Max(1,maxLoaded)))break;desired.Add(r.Scene);}
 foreach(var scene in new List<string>(owned)){if(desired.Contains(scene))continue;var s=SceneManager.GetSceneByName(scene);if(s.isLoaded){if(s==SceneManager.GetActiveScene())continue;var op=SceneManager.UnloadSceneAsync(s);if(op==null)continue;yield return op;}owned.Remove(scene);RegionChanged?.Invoke(scene,false);}
 foreach(var r in candidates){if(!desired.Contains(r.Scene)||SceneManager.GetSceneByName(r.Scene).isLoaded)continue;var op=SceneManager.LoadSceneAsync(r.Scene,LoadSceneMode.Additive);if(op==null)continue;yield return op;if(SceneManager.GetSceneByName(r.Scene).isLoaded){owned.Add(r.Scene);RegionChanged?.Invoke(r.Scene,true);}}
 if(memoryPressure){yield return Resources.UnloadUnusedAssets();memoryPressure=false;}
 }finally{busy=false;}}
 }
}