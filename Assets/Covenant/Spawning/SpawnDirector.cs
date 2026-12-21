using System;
using System.Collections.Generic;
using UnityEngine;
using Covenant.Persistence;
namespace Covenant.Spawning {
 [DefaultExecutionOrder(-50)]
 public sealed class SpawnDirector:MonoBehaviour,ISaveParticipant {
 [SerializeField] WorldSaveService service;[SerializeField] MonoBehaviour environment;[SerializeField,Min(1)]int activeLimit=64;
 readonly Dictionary<string,SpawnInstance> active=new Dictionary<string,SpawnInstance>();
 public SpawnRegistry Registry{get;}=new SpawnRegistry();public string SaveKey=>"world:spawns";
 public double Now=>environment is ISpawnEnvironment e?e.WorldSeconds:Time.timeAsDouble;
 void OnEnable(){if(service==null)service=WorldSaveService.Instance;service?.Register(this);}
 void OnDisable(){service?.Unregister(this);}
 public bool Spawn(string id,SpawnDefinition definition,Vector3 position,Quaternion rotation){if(string.IsNullOrWhiteSpace(id)||definition==null||string.IsNullOrWhiteSpace(definition.Id)||active.Count>=activeLimit||active.ContainsKey(id)||!Registry.Eligible(id,definition,Now))return false;
 foreach(var condition in definition.RequiredConditions??Array.Empty<string>())if(!(environment is ISpawnEnvironment e)||!e.Check(condition))return false;
 if(definition.Respawn==RespawnPolicy.Conditional&&Registry.Get(id)?.Consumed==true&&!(environment is ISpawnEnvironment))return false;
 var prefab=definition.Prefab!=null?definition.Prefab:definition.Item==null?null:definition.Item.WorldPrefab;if(prefab==null)return false;
 var record=Registry.Activate(id,definition,Now);if(record==null)return false;var obj=Instantiate(prefab,position,rotation);var instance=obj.GetComponent<SpawnInstance>();if(instance==null)instance=obj.AddComponent<SpawnInstance>();instance.Bind(this,id,definition);active.Add(id,instance);foreach(var component in obj.GetComponentsInChildren<MonoBehaviour>(true))if(component is ISpawnInitialiser init)init.Initialise(id+":"+record.Generation,definition,definition.Quantity);return true;}
 public bool Consume(SpawnInstance instance){if(instance==null||!active.TryGetValue(instance.Id,out var current)||current!=instance||!Registry.Consume(instance.Id,instance.Definition,Now))return false;active.Remove(instance.Id);Destroy(instance.gameObject);return true;}
 public void Unload(SpawnInstance instance){if(instance!=null&&active.TryGetValue(instance.Id,out var current)&&current==instance){active.Remove(instance.Id);Destroy(instance.gameObject);}}
 public void Detach(SpawnInstance instance){if(instance!=null&&active.TryGetValue(instance.Id,out var current)&&current==instance)active.Remove(instance.Id);}
 public string Capture()=>JsonUtility.ToJson(Registry.Capture());public void Validate(string payload)=>Registry.Validate(JsonUtility.FromJson<SpawnSnapshot>(payload));
 public void Restore(string payload){Registry.Restore(JsonUtility.FromJson<SpawnSnapshot>(payload));foreach(var instance in new List<SpawnInstance>(active.Values))Unload(instance);}
 }
 }