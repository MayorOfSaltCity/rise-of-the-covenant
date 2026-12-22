using System;
using UnityEngine;
using Covenant.Persistence;
namespace Covenant.Streaming {
 public sealed class RegionalState:MonoBehaviour,ISaveParticipant {
 [Serializable] public sealed class Snapshot {public bool[] Active;}
 [SerializeField] string regionId;[SerializeField] GameObject[] persistentObjects;[SerializeField] WorldSaveService service;
 public string SaveKey=>"region:"+regionId;
 void OnEnable(){if(service==null)service=WorldSaveService.Instance;service?.Register(this);}
 void OnDisable(){service?.Unregister(this);}
 public string Capture(){var objects=persistentObjects??Array.Empty<GameObject>();var state=new Snapshot{Active=new bool[objects.Length]};for(int i=0;i<objects.Length;i++)state.Active[i]=objects[i]!=null&&objects[i].activeSelf;return JsonUtility.ToJson(state);}
 public void Validate(string payload){var s=JsonUtility.FromJson<Snapshot>(payload);if(s==null||s.Active==null||s.Active.Length!=(persistentObjects?.Length??0))throw new ArgumentException("Invalid regional state");}
 public void Restore(string payload){Validate(payload);var s=JsonUtility.FromJson<Snapshot>(payload);for(int i=0;i<s.Active.Length;i++)if(persistentObjects[i]!=null&&persistentObjects[i]!=gameObject)persistentObjects[i].SetActive(s.Active[i]);}
 }
}