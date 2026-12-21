using System;
using UnityEngine;
using Covenant.Inventory;
namespace Covenant.Spawning {
 public enum SpawnKind {Item,Resource,Npc,Creep,Container}
 public enum RespawnPolicy {Never,Timed,Conditional}
 [CreateAssetMenu(menuName="Covenant/Spawn Definition")]
 public sealed class SpawnDefinition:ScriptableObject {
 public string Id;public SpawnKind Kind;public GameObject Prefab;public ItemDefinition Item;[Min(1)]public int Quantity=1;public bool Unique;public RespawnPolicy Respawn;[Min(0)]public float DelaySeconds;public string[] RequiredConditions;
 }
 public interface ISpawnEnvironment {double WorldSeconds{get;}bool Check(string condition);}
 public interface ISpawnInitialiser {void Initialise(string instanceId,SpawnDefinition definition,int quantity);}
 [Serializable] public sealed class SpawnRecord {public string Id,DefinitionId;public bool Consumed;public string PendingLoot;public double EligibleAt;public int Generation;}
 [Serializable] public sealed class SpawnSnapshot {public SpawnRecord[] Records;public double WorldSeconds;}
 }