using System;
using System.Collections.Generic;
using UnityEngine;
using Covenant.Inventory;
using Covenant.Persistence;
namespace Covenant.Quests {
 public sealed class QuestJournal:MonoBehaviour,ISaveParticipant {
 [SerializeField] QuestDefinition[] definitions;
 [SerializeField] WorldSaveService service;
 readonly Dictionary<string,QuestState> states=new Dictionary<string,QuestState>(StringComparer.Ordinal);
 readonly HashSet<string> events=new HashSet<string>(StringComparer.Ordinal);
 double clock;
 public string SaveKey=>"world:quests";
 public event Action Changed;
 void OnEnable(){if(service==null)service=WorldSaveService.Instance;service?.Register(this);}
 void OnDisable(){service?.Unregister(this);}
 void Update()=>Advance(Time.deltaTime);
 public void Advance(double seconds){if(seconds<0||double.IsNaN(seconds)||double.IsInfinity(seconds))throw new ArgumentException();clock+=seconds;bool changed=false;foreach(var s in states.Values)if((s.Status==QuestStatus.Active||s.Status==QuestStatus.Ready)&&s.Deadline>0&&clock>=s.Deadline){s.Status=QuestStatus.Failed;changed=true;}if(changed)Changed?.Invoke();}
 QuestDefinition Find(string id)=>Array.Find(definitions??Array.Empty<QuestDefinition>(),d=>d!=null&&d.Id==id);
 public QuestStatus? Status(string id)=>states.TryGetValue(id,out var s)?s.Status:(QuestStatus?)null;
 public bool Accept(string id,string giver){var d=Find(id);if(d==null||d.GiverId!=giver||states.ContainsKey(id)||d.Objectives==null||d.Objectives.Length==0)return false;foreach(var p in d.Prerequisites??Array.Empty<string>())if(Status(p)!=QuestStatus.Completed)return false;foreach(var o in d.Objectives)if(o==null||o.Count<1||string.IsNullOrEmpty(o.Target))return false;states.Add(id,new QuestState{Id=id,Status=QuestStatus.Active,Progress=new int[d.Objectives.Length],Deadline=d.DeadlineSeconds>0?clock+d.DeadlineSeconds:0});Changed?.Invoke();return true;}
 public bool Report(string eventId,ObjectiveKind kind,string target,int count=1){if(string.IsNullOrWhiteSpace(eventId)||count<1||!events.Add(eventId))return false;bool changed=false;foreach(var s in states.Values){if(s.Status!=QuestStatus.Active)continue;var d=Find(s.Id);bool complete=true;for(int i=0;i<d.Objectives.Length;i++){var o=d.Objectives[i];if(o.Kind==kind&&o.Target==target){s.Progress[i]=(int)Math.Min(o.Count,(long)s.Progress[i]+count);changed=true;}if(s.Progress[i]<o.Count)complete=false;}if(complete)s.Status=QuestStatus.Ready;}if(changed)Changed?.Invoke();return changed;}
 public bool Complete(string id,string giver,string outcome,InventoryModel inventory){if(inventory==null||!states.TryGetValue(id,out var s)||s.Status!=QuestStatus.Ready)return false;var d=Find(id);if(d.GiverId!=giver)return false;var reward=Array.Find(d.Outcomes??Array.Empty<QuestOutcome>(),o=>o!=null&&o.Id==outcome);if(reward==null)return false;var before=inventory.Capture();foreach(var item in reward.Items??Array.Empty<QuestReward>())if(item==null||!inventory.Add(item.ItemId,item.Quantity)){inventory.Restore(before);return false;}if(!inventory.Credit(reward.Gold)){inventory.Restore(before);return false;}s.Status=QuestStatus.Completed;s.Outcome=outcome;Changed?.Invoke();return true;}
 public string Capture()=>JsonUtility.ToJson(new QuestSnapshot{States=new List<QuestState>(states.Values).ToArray(),EventIds=new List<string>(events).ToArray(),Clock=clock});
 public void Validate(string payload){var snap=JsonUtility.FromJson<QuestSnapshot>(payload);if(snap==null||snap.States==null||snap.EventIds==null||snap.Clock<0||double.IsNaN(snap.Clock)||double.IsInfinity(snap.Clock))throw new ArgumentException("Invalid quest snapshot");var ids=new HashSet<string>();foreach(var s in snap.States){var d=s==null?null:Find(s.Id);if(d==null||!ids.Add(s.Id)||!Enum.IsDefined(typeof(QuestStatus),s.Status)||s.Progress==null||s.Progress.Length!=d.Objectives.Length||s.Deadline<0||double.IsNaN(s.Deadline)||double.IsInfinity(s.Deadline))throw new ArgumentException("Invalid quest state");for(int i=0;i<s.Progress.Length;i++)if(s.Progress[i]<0||s.Progress[i]>d.Objectives[i].Count)throw new ArgumentException("Invalid objective progress");}}
 public void Restore(string payload){Validate(payload);var snap=JsonUtility.FromJson<QuestSnapshot>(payload);states.Clear();events.Clear();clock=snap.Clock;foreach(var s in snap.States)states.Add(s.Id,s);foreach(var e in snap.EventIds)events.Add(e);Changed?.Invoke();}
 }
}