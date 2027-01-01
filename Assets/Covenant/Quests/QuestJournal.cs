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
 readonly HashSet<string> unlocked=new HashSet<string>(StringComparer.Ordinal),locked=new HashSet<string>(StringComparer.Ordinal),flags=new HashSet<string>(StringComparer.Ordinal);
 public bool HasFlag(string flag)=>flags.Contains(flag);
 // Read only authenticated, committed branches. The government owns idempotent receipt processing.
 public IEnumerable<CommittedCivicImpact> CivicImpacts()
 {
  foreach(var state in states.Values)
  {
   if(state.Status!=QuestStatus.Completed)continue;
   var outcome=Array.Find(Find(state.Id)?.Outcomes??Array.Empty<QuestOutcome>(),o=>o!=null&&o.Id==state.Outcome);
   var impacts=outcome?.CivicImpacts??Array.Empty<QuestCivicImpact>();
   for(int i=0;i<impacts.Length;i++)if(impacts[i]!=null)
    yield return new CommittedCivicImpact{Receipt="quest:"+state.Id+":"+state.Outcome+":"+i,Impact=impacts[i]};
  }
 }
 public IEnumerable<CommittedQuestTrust> TrustImpacts()
 {
  foreach(var state in states.Values)
  {
   if(state.Status!=QuestStatus.Completed&&state.Status!=QuestStatus.Failed)continue;
   var d=Find(state.Id);if(d==null||string.IsNullOrWhiteSpace(d.GiverId))continue;
   bool success=state.Status==QuestStatus.Completed;
   var outcome=success?Array.Find(d.Outcomes??Array.Empty<QuestOutcome>(),o=>o!=null&&o.Id==state.Outcome):d.UnsuccessfulOutcome;
   int delta=outcome!=null&&outcome.OverrideTrustDelta?Mathf.Clamp(outcome.TrustDelta,-100,100):success?10:-10;
   yield return new CommittedQuestTrust{Receipt="quest-trust:"+state.Id,Giver=d.GiverId,Outcome=state.Id+": "+state.Outcome,Delta=delta};
  }
 }
 public string Outcome(string id)=>states.TryGetValue(id,out var s)?s.Outcome:null;
 bool Conditions(string[] required,string[] forbidden){foreach(var f in required??Array.Empty<string>())if(!flags.Contains(f))return false;foreach(var f in forbidden??Array.Empty<string>())if(flags.Contains(f))return false;return true;}
 public Func<string,int> FactionLoyalty; public Func<int> CharacterLevel;
 public bool Eligible(QuestDefinition d){if(d==null)return false;if(d.MinimumLevel>0&&(CharacterLevel==null||CharacterLevel()<d.MinimumLevel))return false;if(d.MinimumLoyalty==0)return true;if(FactionLoyalty==null||string.IsNullOrWhiteSpace(d.Faction))return false;int loyalty=FactionLoyalty(d.Faction);return d.MinimumLoyalty>0?loyalty>=d.MinimumLoyalty:loyalty<=d.MinimumLoyalty;}
 public bool HasOffer(string giver){if(string.IsNullOrEmpty(giver))return false;foreach(var d in definitions??Array.Empty<QuestDefinition>())if(d!=null&&d.GiverId==giver&&IsAvailable(d.Id))return true;return false;}
 public bool IsAvailable(string id){var d=Find(id);if(!Eligible(d)||states.ContainsKey(id)||locked.Contains(id)||(d.RequiresUnlock&&!unlocked.Contains(id))||!Conditions(d.RequiredFlags,d.ForbiddenFlags))return false;foreach(var p in d.Prerequisites??Array.Empty<string>())if(!IsResolved(p))return false;return true;}
 public string[] AvailableOutcomes(string id){var d=Find(id);if(d==null||Status(id)!=QuestStatus.Ready)return Array.Empty<string>();var result=new List<string>();foreach(var o in d.Outcomes??Array.Empty<QuestOutcome>())if(o!=null&&!string.IsNullOrWhiteSpace(o.Id)&&Conditions(o.RequiredFlags,o.ForbiddenFlags)&&ValidBranch(o))result.Add(o.Id);return result.ToArray();}
 bool ValidBranch(QuestOutcome o){var targets=new HashSet<string>(StringComparer.Ordinal);foreach(var id in o.Unlocks??Array.Empty<string>())if(Find(id)==null||locked.Contains(id)||!targets.Add(id))return false;foreach(var id in o.Locks??Array.Empty<string>())if(Find(id)==null||states.ContainsKey(id)||!targets.Add(id))return false;var fs=new HashSet<string>(StringComparer.Ordinal);foreach(var f in o.SetFlags??Array.Empty<string>())if(string.IsNullOrWhiteSpace(f)||!fs.Add(f))return false;foreach(var f in o.ClearFlags??Array.Empty<string>())if(string.IsNullOrWhiteSpace(f)||!fs.Add(f))return false;return true;}
 void ApplyBranch(QuestOutcome o){foreach(var id in o.Unlocks??Array.Empty<string>())unlocked.Add(id);foreach(var id in o.Locks??Array.Empty<string>()){unlocked.Remove(id);locked.Add(id);}foreach(var f in o.SetFlags??Array.Empty<string>())flags.Add(f);foreach(var f in o.ClearFlags??Array.Empty<string>())flags.Remove(f);}
 [SerializeField] MonoBehaviour worldClock;
 double? lastWorldSeconds;
 public QuestViewEntry[] Entries(){var list=new List<QuestViewEntry>();foreach(var s in states.Values){var d=Find(s.Id);var lines=new string[d.Objectives.Length];for(int i=0;i<lines.Length;i++)lines[i]=d.Objectives[i].Target+" "+s.Progress[i]+"/"+d.Objectives[i].Count;list.Add(new QuestViewEntry{Id=s.Id,Giver=d.GiverId,Outcome=s.Outcome,Reason=s.ResolutionReason,Completed=System.Linq.Enumerable.Count(System.Linq.Enumerable.Range(0,lines.Length),i=>s.Progress[i]>=d.Objectives[i].Count),Total=lines.Length,Title=d.Title??d.Id,Status=s.Status,Objectives=lines,Remaining=s.Deadline>0&&(s.Status==QuestStatus.Active||s.Status==QuestStatus.Ready)?Math.Max(0,s.Deadline-clock):-1});}return list.ToArray();}
 public string SharedObjectiveFor(string resident)
 {
  foreach(var s in states.Values)
  {
   if(s.Status!=QuestStatus.Active)continue;
   var d=Find(s.Id);
   // Only authored quest givers have a confirmed stake; being a talk target is not consent.
   if(d.GiverId!=resident)continue;
   for(int i=0;i<d.Objectives.Length;i++)
    if(s.Progress[i]<d.Objectives[i].Count&&d.Objectives[i].Kind!=ObjectiveKind.Talk)
     return s.Id+":"+d.Objectives[i].Id;
  }
  return null;
 }
 public bool HasVisitObjective(string location){foreach(var s in states.Values){if(s.Status!=QuestStatus.Active)continue;var d=Find(s.Id);for(int i=0;i<d.Objectives.Length;i++)if(d.Objectives[i].Kind==ObjectiveKind.Visit&&d.Objectives[i].Target==location&&s.Progress[i]<d.Objectives[i].Count)return true;}return false;}
 double clock;
 public static QuestJournal Instance{get;private set;}
 public string SaveKey=>"world:quests";
 public event Action Changed;
 void OnEnable(){foreach(var d in QuestCatalogue.Load())RegisterDefinition(d);Instance=this;if(service==null)service=WorldSaveService.Instance;service?.Register(this);}
 void OnDisable(){if(Instance==this)Instance=null;service?.Unregister(this);}
 void Update(){if(worldClock is IQuestClock source){double now=source.WorldSeconds;if(double.IsNaN(now)||double.IsInfinity(now))return;if(lastWorldSeconds.HasValue&&now>=lastWorldSeconds.Value)Advance(now-lastWorldSeconds.Value);lastWorldSeconds=now;}}
 public void Advance(double seconds){if(seconds<0||double.IsNaN(seconds)||double.IsInfinity(seconds))throw new ArgumentException();clock+=seconds;bool changed=false;foreach(var s in states.Values)if((s.Status==QuestStatus.Active||s.Status==QuestStatus.Ready)&&s.Deadline>0&&clock>=s.Deadline){ResolveUnsuccessful(s,"expired");changed=true;}if(changed)Changed?.Invoke();}
 public void BindClock(MonoBehaviour source){if(source is IQuestClock){worldClock=source;lastWorldSeconds=null;}}
 public bool RegisterDefinition(QuestDefinition definition){if(!QuestCatalogue.Valid(definition)||Find(definition.Id)!=null)return false;var list=new List<QuestDefinition>(definitions??Array.Empty<QuestDefinition>());list.Add(definition);definitions=list.ToArray();return true;}
 public bool ObjectiveDone(string id,int index)=>states.TryGetValue(id,out var state)&&index>=0&&index<state.Progress.Length&&state.Progress[index]>=Find(id).Objectives[index].Count;
 QuestDefinition Find(string id)=>Array.Find(definitions??Array.Empty<QuestDefinition>(),d=>d!=null&&d.Id==id);
 public bool IsResolved(string id)=>Status(id)==QuestStatus.Completed||Status(id)==QuestStatus.Failed;
 public bool ResolveWithoutSuccess(string id,string reason){if(!states.TryGetValue(id,out var s)||(s.Status!=QuestStatus.Active&&s.Status!=QuestStatus.Ready)||string.IsNullOrWhiteSpace(reason))return false;ResolveUnsuccessful(s,reason);Changed?.Invoke();return true;}
 void ResolveUnsuccessful(QuestState s,string reason){var d=Find(s.Id);var o=d.UnsuccessfulOutcome;if(o!=null&&Conditions(o.RequiredFlags,o.ForbiddenFlags)&&ValidBranch(o))ApplyBranch(o);s.Status=QuestStatus.Failed;s.Outcome="unsuccessful:"+reason;s.ResolutionReason=reason;s.ResolvedAt=clock;RecordResolution(s);}
 void RecordResolution(QuestState s){var next=Find(s.Id)?.ContinuationQuestId;if(!string.IsNullOrEmpty(next)&&Find(next)!=null){locked.Remove(next);unlocked.Add(next);}flags.Add("quest:"+s.Id+":resolved");flags.Add("quest:"+s.Id+":outcome:"+s.Outcome);}
 public QuestState Memory(string id){if(!IsResolved(id)||!states.TryGetValue(id,out var s))return null;return new QuestState{Id=s.Id,Outcome=s.Outcome,Status=s.Status,Progress=(int[])s.Progress.Clone(),Deadline=s.Deadline,ResolvedAt=s.ResolvedAt,ResolutionReason=s.ResolutionReason};}
 public QuestStatus? Status(string id)=>states.TryGetValue(id,out var s)?s.Status:(QuestStatus?)null;
 public bool Accept(string id,string giver){var d=Find(id);if(!IsAvailable(id)||d.GiverId!=giver||states.ContainsKey(id)||d.Objectives==null||d.Objectives.Length==0)return false;foreach(var p in d.Prerequisites??Array.Empty<string>())if(!IsResolved(p))return false;foreach(var o in d.Objectives)if(o==null||o.Count<1||string.IsNullOrEmpty(o.Target))return false;states.Add(id,new QuestState{Id=id,Status=QuestStatus.Active,Progress=new int[d.Objectives.Length],Deadline=d.DeadlineSeconds>0?clock+d.DeadlineSeconds:0});Changed?.Invoke();return true;}
 public bool Report(string eventId,ObjectiveKind kind,string target,int count=1){if(string.IsNullOrWhiteSpace(eventId)||count<1||!events.Add(eventId))return false;bool changed=false;foreach(var s in states.Values){if(s.Status!=QuestStatus.Active)continue;var d=Find(s.Id);bool complete=true;for(int i=0;i<d.Objectives.Length;i++){var o=d.Objectives[i];if(o.Kind==kind&&o.Target==target){s.Progress[i]=(int)Math.Min(o.Count,(long)s.Progress[i]+count);changed=true;}if(s.Progress[i]<o.Count)complete=false;}if(complete)s.Status=QuestStatus.Ready;}if(changed)Changed?.Invoke();return changed;}
 public bool Complete(string id,string giver,string outcome,InventoryModel inventory){if(inventory==null||!states.TryGetValue(id,out var s)||s.Status!=QuestStatus.Ready)return false;var d=Find(id);if(d.GiverId!=giver)return false;var reward=Array.Find(d.Outcomes??Array.Empty<QuestOutcome>(),o=>o!=null&&o.Id==outcome);if(reward==null||!Conditions(reward.RequiredFlags,reward.ForbiddenFlags)||!ValidBranch(reward))return false;var before=inventory.Capture();foreach(var item in reward.Items??Array.Empty<QuestReward>())if(item==null||!inventory.Add(item.ItemId,item.Quantity)){inventory.Restore(before);return false;}if(!inventory.Credit(reward.Gold)){inventory.Restore(before);return false;}ApplyBranch(reward);s.Status=QuestStatus.Completed;s.Outcome=outcome;s.ResolutionReason="completed";s.ResolvedAt=clock;RecordResolution(s);Changed?.Invoke();return true;}
 public string Capture()=>JsonUtility.ToJson(new QuestSnapshot{States=new List<QuestState>(states.Values).ToArray(),EventIds=new List<string>(events).ToArray(),Clock=clock,Unlocked=new List<string>(unlocked).ToArray(),Locked=new List<string>(locked).ToArray(),Flags=new List<string>(flags).ToArray()});
 public void Validate(string payload){var snap=JsonUtility.FromJson<QuestSnapshot>(payload);if(snap==null||snap.States==null||snap.EventIds==null||snap.Clock<0||double.IsNaN(snap.Clock)||double.IsInfinity(snap.Clock))throw new ArgumentException("Invalid quest snapshot");var branchIds=new HashSet<string>();foreach(var id in snap.Unlocked??Array.Empty<string>())if(Find(id)==null||!branchIds.Add(id))throw new ArgumentException("Invalid unlock");foreach(var id in snap.Locked??Array.Empty<string>())if(Find(id)==null||!branchIds.Add(id))throw new ArgumentException("Invalid lock");var ids=new HashSet<string>();foreach(var s in snap.States){var d=s==null?null:Find(s.Id);if(d==null||!ids.Add(s.Id)||!Enum.IsDefined(typeof(QuestStatus),s.Status)||s.Progress==null||s.Progress.Length!=d.Objectives.Length||s.Deadline<0||double.IsNaN(s.Deadline)||double.IsInfinity(s.Deadline))throw new ArgumentException("Invalid quest state");for(int i=0;i<s.Progress.Length;i++)if(s.Progress[i]<0||s.Progress[i]>d.Objectives[i].Count)throw new ArgumentException("Invalid objective progress");}}
 public void Restore(string payload){Validate(payload);var snap=JsonUtility.FromJson<QuestSnapshot>(payload);states.Clear();events.Clear();unlocked.Clear();locked.Clear();flags.Clear();foreach(var id in snap.Unlocked??Array.Empty<string>())unlocked.Add(id);foreach(var id in snap.Locked??Array.Empty<string>())locked.Add(id);foreach(var f in snap.Flags??Array.Empty<string>())flags.Add(f);clock=snap.Clock;lastWorldSeconds=null;foreach(var s in snap.States){if(s.Status==QuestStatus.Failed){if(string.IsNullOrEmpty(s.Outcome))s.Outcome="unsuccessful:legacy";}states.Add(s.Id,s);if(s.Status==QuestStatus.Completed)RecordResolution(s);}foreach(var e in snap.EventIds)events.Add(e);Changed?.Invoke();}
 }
}