using System;
using System.Collections.Generic;
using UnityEngine;
using Covenant.WorldMemory;
namespace Covenant.Integration {
 public sealed class NpcWorldHost:MonoBehaviour {
 [SerializeField] CombatMemoryBridge combatMemory;
 readonly Dictionary<string,NpcIdentity> active=new Dictionary<string,NpcIdentity>();
 readonly HashSet<string> registered=new HashSet<string>();
 public WorldMind World{get;private set;}
 void Awake(){EnsureWorld();}
 public void EnsureWorld(){if(World==null){World=new WorldMind();combatMemory?.Bind(World);}}
 public bool Register(NpcIdentity npc,Relationship[] relationships){
 if(npc==null||string.IsNullOrWhiteSpace(npc.Id)||active.ContainsKey(npc.Id))return false;
 if(registered.Add(npc.Id)&&!World.IsRegistered(npc.Id))World.Register(npc.Id,npc.Personality,relationships??Array.Empty<Relationship>());
 active.Add(npc.Id,npc);npc.GetComponent<CombatEmotionBridge>()?.Bind(npc.Personality);return true;
 }
 public void Unregister(NpcIdentity npc){if(npc!=null&&active.TryGetValue(npc.Id,out var current)&&current==npc)active.Remove(npc.Id);}
 public void RestoreWorld(WorldMind world){World=world??throw new ArgumentNullException(nameof(world));registered.Clear();combatMemory?.Bind(World);foreach(var npc in active.Values){if(!World.IsRegistered(npc.Id))World.Register(npc.Id,npc.Personality,Array.Empty<Relationship>());registered.Add(npc.Id);npc.GetComponent<CombatEmotionBridge>()?.Bind(npc.Personality);}}
 public bool TryGet(string id,out NpcIdentity npc)=>active.TryGetValue(id,out npc);
 }
}