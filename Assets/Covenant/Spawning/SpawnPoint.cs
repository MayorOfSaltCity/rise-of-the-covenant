using UnityEngine;
namespace Covenant.Spawning {
 public sealed class SpawnPoint:MonoBehaviour {
 [SerializeField] SpawnDirector director;[SerializeField] string stableId;[SerializeField] SpawnDefinition definition;[SerializeField] Transform observer;[SerializeField,Min(1)]float range=40;[SerializeField,Min(.25f)]float interval=2;float next;
 void OnDisable(){if(director!=null&&director.TryGet(stableId,out var instance))director.Unload(instance);}
 void Update(){if(Time.time<next||director==null)return;next=Time.time+interval;if(observer!=null&&(observer.position-transform.position).sqrMagnitude>range*range){if(director.TryGet(stableId,out var instance)&&(observer.position-transform.position).sqrMagnitude>range*range*2.25f)director.Unload(instance);return;}director.Spawn(stableId,definition,transform.position,transform.rotation);}
 }
 }