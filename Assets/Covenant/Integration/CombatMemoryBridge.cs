using System;
using UnityEngine;
using Covenant.Combat;
using Covenant.WorldMemory;
namespace Covenant.Integration {
 public sealed class CombatMemoryBridge:MonoBehaviour,ICombatMemorySink {
 public WorldMind World{get;private set;}
 public void Bind(WorldMind world){World=world??throw new ArgumentNullException(nameof(world));}
 public void Observe(string witness,string actor,string target,string location,string description,float severity){
 if(World==null)return;
 var id=Guid.NewGuid();World.Memory.Add(new Memory(id,target,witness,location,QuestWorldClock.SimulationTimestamp,actor+" "+description+" "+target));
 if(description=="Harm")World.Describe(witness,new MemoryFact(id,FactKind.Harm,actor,target,severity));
 }
 }
}