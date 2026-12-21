using System;
using UnityEngine;
using Covenant.Persistence;
using Covenant.Quests;
namespace Covenant.Streaming {
 public sealed class AbstractPopulation:MonoBehaviour,ISaveParticipant {
 [Serializable]public sealed class Resident {public string Id,Region;public float Hunger,Thirst,Fatigue;public double LastSeconds;public bool Initialized;}
 [Serializable]public sealed class Snapshot {public Resident[] Residents;}
 [SerializeField] Resident[] residents;[SerializeField] RegionStreamer streamer;[SerializeField] MonoBehaviour clockSource;[SerializeField] WorldSaveService service;
 public string SaveKey=>"world:abstract-population";
 void OnEnable(){if(service==null)service=WorldSaveService.Instance;service?.Register(this);}
 void OnDisable(){service?.Unregister(this);}
 public Resident Find(string id)=>Array.Find(residents??Array.Empty<Resident>(),r=>r!=null&&r.Id==id);
 public static void Advance(Resident r,double now,bool abstracted){if(r==null||double.IsNaN(now)||double.IsInfinity(now)||now<0)return;double elapsed=r.Initialized?Math.Max(0,now-r.LastSeconds):0;r.Initialized=true;r.LastSeconds=now;if(!abstracted)return;float hours=(float)Math.Min(elapsed/3600,1000);r.Hunger=Mathf.Clamp(r.Hunger+hours*4,0,100);r.Thirst=Mathf.Clamp(r.Thirst+hours*6,0,100);r.Fatigue=Mathf.Clamp(r.Fatigue+hours*3,0,100);}
 void Update(){if(streamer==null||!(clockSource is IQuestClock clock))return;foreach(var r in residents??Array.Empty<Resident>())if(r!=null)Advance(r,clock.WorldSeconds,!streamer.IsRegionLoaded(r.Region));}
 public string Capture()=>JsonUtility.ToJson(new Snapshot{Residents=residents??Array.Empty<Resident>()});
 public void Validate(string payload){var s=JsonUtility.FromJson<Snapshot>(payload);if(s==null||s.Residents==null)throw new ArgumentException("Invalid population");var ids=new System.Collections.Generic.HashSet<string>();foreach(var r in s.Residents)if(r==null||string.IsNullOrWhiteSpace(r.Id)||!ids.Add(r.Id)||double.IsNaN(r.LastSeconds)||double.IsInfinity(r.LastSeconds)||r.LastSeconds<0||!Valid(r.Hunger)||!Valid(r.Thirst)||!Valid(r.Fatigue))throw new ArgumentException("Invalid resident");}
 static bool Valid(float v)=>v>=0&&v<=100;
 public void Restore(string payload){Validate(payload);residents=JsonUtility.FromJson<Snapshot>(payload).Residents;}
 }
}