using System;
using UnityEngine;
using Covenant.WorldMemory;
namespace Covenant.Integration {
 public sealed class NpcEmotionRefresh:MonoBehaviour {
 [SerializeField] NpcWorldHost host;[SerializeField] NpcIdentity identity;[SerializeField] NpcIdentity focus;[SerializeField] float interval=2;float next;
 void Update(){if(Time.time<next||host==null||identity==null||!host.TryGet(identity.Id,out var registered)||registered!=identity)return;next=Time.time+Mathf.Max(.25f,interval);identity.SetEmotion(host.World.Evaluate(identity.Id,focus==null?identity.Id:focus.Id,QuestWorldClock.SimulationTimestamp,interval,new SituationalContext(0,0,1,0)));}
 }
}