using System;
using System.Collections.Generic;
using UnityEngine;
using Covenant.Persistence;
namespace Covenant.Spawning {
 [DefaultExecutionOrder(-50)]
 public sealed class SpawnDirector:MonoBehaviour,ISaveParticipant {
 [SerializeField] WorldSaveService service;[SerializeField] MonoBehaviour environment;[SerializeField,Min(1)]int activeLimit=64;
 [SerializeField] SpawnPool pool;
 readonly Dictionary<string,SpawnInstance> active=new Dictionary<string,SpawnInstance>();
 public SpawnRegistry Registry{get;}=new SpawnRegistry();public string SaveKey=>"world:spawns";
 double fallbackSeconds;public double Now=>environment is ISpawnEnvironment e?e.WorldSeconds:fallbackSeconds;void Update(){fallbackSeconds+=Time.deltaTime;}
 public bool TryGet(string id,out SpawnInstance instance)=>active.TryGetValue(id,out instance);
 [SerializeField] int npcLimit=24,creepLimit=24;
 bool WithinQuota(SpawnKind kind){int limit=kind==SpawnKind.Npc?npcLimit:kind==SpawnKind.Creep?creepLimit:activeLimit;int count=0;foreach(var a in active.Values)if(a.Definition.Kind==kind)count++;return count<limit;}
 void OnEnable(){if(service==null)service=WorldSaveService.Instance;service?.Register(this);}
 void OnDisable(){service?.Unregister(this);}
 public bool Spawn(string id,SpawnDefinition definition,Vector3 position,Quaternion rotation){if(string.IsNullOrWhiteSpace(id)||definition==null||string.IsNullOrWhiteSpace(definition.Id)||active.Count>=activeLimit||!WithinQuota(definition.Kind)||active.ContainsKey(id)||!Registry.Eligible(id,definition,Now))return false;
 foreach(var condition in definition.RequiredConditions??Array.Empty<string>())if(!(environment is ISpawnEnvironment e)||!e.Check(condition))return false;
 if(definition.Respawn==RespawnPolicy.Conditional&&Registry.Get(id)?.Consumed==true&&!(environment is ISpawnEnvironment))return false;
 var prefab=definition.Prefab!=null?definition.Prefab:definition.Item==null?null:definition.Item.WorldPrefab;if(prefab==null)return false;
 var record=Registry.Activate(id,definition,Now);if(record==null)return false;var obj=pool!=null?pool.Rent(prefab,position,rotation):Instantiate(prefab,position,rotation);var instance=obj.GetComponent<SpawnInstance>();if(instance==null)instance=obj.AddComponent<SpawnInstance>();instance.Bind(this,id,definition);active.Add(id,instance);foreach(var component in obj.GetComponentsInChildren<MonoBehaviour>(true))if(component is ISpawnInitialiser init)init.Initialise(id+":"+record.Generation,definition,definition.Quantity);obj.SetActive(true);return true;}
 public bool Consume(SpawnInstance instance){if(instance==null||!active.TryGetValue(instance.Id,out var current)||current!=instance||!Registry.Consume(instance.Id,instance.Definition,Now))return false;active.Remove(instance.Id);Release(instance);return true;}
 public void Unload(SpawnInstance instance){if(instance!=null&&active.TryGetValue(instance.Id,out var current)&&current==instance){active.Remove(instance.Id);Release(instance);}}
 void Release(SpawnInstance instance){foreach(var loot in instance.GetComponentsInChildren<DefeatLoot>(true))loot.FlushDefeat();var d=instance.Definition;var prefab=d.Prefab!=null?d.Prefab:d.Item==null?null:d.Item.WorldPrefab; if(pool!=null&&prefab!=null&&instance.GetComponentInChildren<DefeatLoot>(true)==null&&instance.Definition.Kind!=SpawnKind.Npc&&instance.Definition.Kind!=SpawnKind.Creep)pool.Return(prefab,instance.gameObject);else Destroy(instance.gameObject);}
 public void Detach(SpawnInstance instance){if(instance!=null&&active.TryGetValue(instance.Id,out var current)&&current==instance)active.Remove(instance.Id);}
 public string Capture(){foreach(var instance in active.Values)foreach(var loot in instance.GetComponentsInChildren<DefeatLoot>(true))loot.FlushDefeat();var s=Registry.Capture();s.WorldSeconds=fallbackSeconds;return JsonUtility.ToJson(s);}public void Validate(string payload)=>Registry.Validate(JsonUtility.FromJson<SpawnSnapshot>(payload));
 public void Restore(string payload){var s=JsonUtility.FromJson<SpawnSnapshot>(payload);Registry.Restore(s);fallbackSeconds=s.WorldSeconds;foreach(var instance in new List<SpawnInstance>(active.Values))Unload(instance);}
 }
 }