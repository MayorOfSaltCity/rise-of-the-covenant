using System;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using Covenant.Quests;
using Covenant.WorldMemory;
namespace Covenant.Integration {
 [RequireComponent(typeof(NpcWorldHost))]
 public sealed class QuestMemoryBridge:MonoBehaviour {
 [Serializable] public sealed class Consequence {
 public string QuestId,OutcomeId,Originator,Location,Actor="Iren",Target,Description;
 public string[] Witnesses;
 public FactKind Kind;
 [Range(0,1)] public float Severity=.5f;
 }
 [SerializeField] QuestJournal journal;
 [SerializeField] Consequence[] consequences;
 NpcWorldHost host;
 QuestJournal subscribed;
 void OnEnable(){host=GetComponent<NpcWorldHost>();}
 void OnDisable(){if(subscribed!=null)subscribed.Changed-=Refresh;subscribed=null;}
 void LateUpdate(){var current=journal!=null?journal:QuestJournal.Instance;if(current!=subscribed){if(subscribed!=null)subscribed.Changed-=Refresh;subscribed=current;if(subscribed!=null)subscribed.Changed+=Refresh;}Refresh();}
 static Guid Key(string quest,string outcome,string origin,string target,string description){using(var sha=SHA256.Create()){var bytes=sha.ComputeHash(Encoding.UTF8.GetBytes(string.Join("\u001f",quest,outcome,origin,target,description)));var id=new byte[16];Array.Copy(bytes,id,16);return new Guid(id);}}
 void Refresh(){
 if(subscribed==null||host==null||host.World==null)return;
 var world=host.World;
 foreach(var c in consequences??Array.Empty<Consequence>()){
 if(c==null||string.IsNullOrWhiteSpace(c.QuestId)||string.IsNullOrWhiteSpace(c.Originator)||string.IsNullOrWhiteSpace(c.Target)||string.IsNullOrWhiteSpace(c.Actor)||string.IsNullOrWhiteSpace(c.Description))continue;
 var state=subscribed.Memory(c.QuestId);if(state==null||state.Outcome==null)continue;
 if(c.OutcomeId!=state.Outcome&&!(c.OutcomeId=="unsuccessful:*"&&state.Outcome.StartsWith("unsuccessful:",StringComparison.Ordinal)))continue;
 var id=Key(c.QuestId,state.Outcome,c.Originator,c.Target,c.Description);
 var now=QuestWorldClock.SimulationTimestamp;
 if(!world.Memory.Knows(c.Originator,id)){
 world.Memory.Add(new Memory(id,c.Actor,c.Originator,c.Location,now,c.Description));
 world.Describe(c.Originator,new MemoryFact(id,c.Kind,c.Actor,c.Target,Mathf.Clamp01(c.Severity)));
 }
 foreach(var witness in c.Witnesses??Array.Empty<string>())if(!string.IsNullOrWhiteSpace(witness)&&!world.Memory.Knows(witness,id))world.Memory.Share(c.Originator,witness,id,now);
 }
 }
 }
}