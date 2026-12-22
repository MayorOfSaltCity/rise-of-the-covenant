using UnityEngine;
using Covenant.Combat;
using Covenant.Persistence;
namespace Covenant.Integration {
 public sealed class BossEncounterSave:MonoBehaviour,ISaveParticipant {
 [SerializeField] WorldSaveService service;[SerializeField] BossEncounter encounter;[SerializeField] string stableId;
 public string SaveKey=>"encounter:"+stableId;
 void OnEnable(){if(service==null)service=WorldSaveService.Instance;service?.Register(this);}
 void OnDisable(){service?.Unregister(this);}
 public string Capture()=>JsonUtility.ToJson(encounter.Capture());
 public void Validate(string payload)=>encounter.Validate(JsonUtility.FromJson<BossEncounter.SavedEncounter>(payload));
 public void Restore(string payload)=>encounter.Restore(JsonUtility.FromJson<BossEncounter.SavedEncounter>(payload));
 }
}