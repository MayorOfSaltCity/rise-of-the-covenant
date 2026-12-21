using System;
using System.Collections.Generic;
using UnityEngine;
using Covenant.Persistence;
using Covenant.Quests;
namespace Covenant.Factions {
 public sealed class FactionDirector:MonoBehaviour,ISaveParticipant {
 [SerializeField] FactionDefinition[] factions;[SerializeField] FactionRelation[] initialRelations;[SerializeField] Territory[] initialTerritories;[SerializeField] WorldSaveService service;[SerializeField] QuestJournal quests;
 readonly Dictionary<string,int> reputation=new Dictionary<string,int>(StringComparer.Ordinal);
 readonly List<FactionRelation> relations=new List<FactionRelation>();readonly Dictionary<string,string> territories=new Dictionary<string,string>(StringComparer.Ordinal);readonly HashSet<string> events=new HashSet<string>(StringComparer.Ordinal);
 public string Allegiance{get;private set;}public string SaveKey=>"world:factions";public event Action Changed;
 FactionDefinition Find(string id)=>Array.Find(factions??Array.Empty<FactionDefinition>(),f=>f!=null&&f.Id==id);
 public bool Exists(string id){var f=Find(id);return f!=null&&(string.IsNullOrEmpty(f.RequiredFlag)||(quests!=null?quests:QuestJournal.Instance)?.HasFlag(f.RequiredFlag)==true);}
 void Awake(){foreach(var f in factions??Array.Empty<FactionDefinition>())if(f!=null&&!string.IsNullOrEmpty(f.Id))reputation[f.Id]=Mathf.Clamp(f.InitialReputation,-100,100);foreach(var r in initialRelations??Array.Empty<FactionRelation>())if(r!=null&&Find(r.From)!=null&&Find(r.To)!=null)relations.Add(new FactionRelation{From=r.From,To=r.To,Standing=Mathf.Clamp(r.Standing,-100,100)});foreach(var t in initialTerritories??Array.Empty<Territory>())if(t!=null&&!string.IsNullOrEmpty(t.Id))territories[t.Id]=t.Owner;}
 void OnEnable(){if(service==null)service=WorldSaveService.Instance;service?.Register(this);}
 void OnDisable(){service?.Unregister(this);}
 public int Reputation(string id)=>id!=null&&reputation.TryGetValue(id,out var v)?v:0;
 public ReputationTier Tier(string id){int v=Reputation(id);return v<=-60?ReputationTier.Hostile:v<=-20?ReputationTier.Unfriendly:v>=60?ReputationTier.Allied:v>=20?ReputationTier.Friendly:ReputationTier.Neutral;}
 public int Standing(string from,string to)=>from==to?100:relations.Find(r=>r.From==from&&r.To==to)?.Standing??0;
 public bool SetStanding(string from,string to,int value){if(!Exists(from)||!Exists(to)||from==to)return false;var r=relations.Find(x=>x.From==from&&x.To==to);if(r==null){r=new FactionRelation{From=from,To=to};relations.Add(r);}r.Standing=Mathf.Clamp(value,-100,100);Changed?.Invoke();return true;}
 public bool Apply(string eventId,string faction,int delta,bool propagate=true){if(string.IsNullOrWhiteSpace(eventId)||!Exists(faction)||!events.Add(eventId))return false;Adjust(faction,delta);if(propagate)foreach(var f in factions)if(f!=null&&f.Id!=faction&&Exists(f.Id))Adjust(f.Id,(int)Math.Round(delta*(Standing(f.Id,faction)/200d)));Changed?.Invoke();return true;}
 void Adjust(string id,int delta){reputation[id]=(int)Math.Max(-100,Math.Min(100,(long)Reputation(id)+delta));}
 public bool Join(string id){if(id!=null&&(!Exists(id)||Reputation(id)<20))return false;Allegiance=id;Changed?.Invoke();return true;}
 public string Owner(string territory)=>territory!=null&&territories.TryGetValue(territory,out var id)?id:null;
 public bool Transfer(string territory,string owner){if(territory==null||!territories.ContainsKey(territory)||owner!=null&&!Exists(owner))return false;territories[territory]=owner;Changed?.Invoke();return true;}
 public string Capture(){var rep=new List<ReputationEntry>();foreach(var p in reputation)rep.Add(new ReputationEntry{Id=p.Key,Value=p.Value});var land=new List<Territory>();foreach(var p in territories)land.Add(new Territory{Id=p.Key,Owner=p.Value});return JsonUtility.ToJson(new FactionSnapshot{Reputation=rep.ToArray(),Relations=relations.ToArray(),Territories=land.ToArray(),Events=new List<string>(events).ToArray(),Allegiance=Allegiance});}
 public void Validate(string payload){var s=JsonUtility.FromJson<FactionSnapshot>(payload);if(s==null||s.Reputation==null||s.Relations==null||s.Territories==null||s.Events==null||!string.IsNullOrEmpty(s.Allegiance)&&Find(s.Allegiance)==null)throw new ArgumentException("Invalid faction snapshot");var ids=new HashSet<string>();foreach(var r in s.Reputation)if(r==null||Find(r.Id)==null||!ids.Add(r.Id)||r.Value< -100||r.Value>100)throw new ArgumentException("Invalid reputation");ids.Clear();foreach(var r in s.Relations)if(r==null||Find(r.From)==null||Find(r.To)==null||r.From==r.To||r.Standing< -100||r.Standing>100||!ids.Add(r.From+"\n"+r.To))throw new ArgumentException("Invalid relation");ids.Clear();foreach(var t in s.Territories)if(t==null||string.IsNullOrEmpty(t.Id)||!ids.Add(t.Id)||!string.IsNullOrEmpty(t.Owner)&&Find(t.Owner)==null)throw new ArgumentException("Invalid territory");}
 public void Restore(string payload){Validate(payload);var s=JsonUtility.FromJson<FactionSnapshot>(payload);reputation.Clear();relations.Clear();territories.Clear();events.Clear();foreach(var r in s.Reputation)reputation.Add(r.Id,r.Value);relations.AddRange(s.Relations);foreach(var t in s.Territories)territories.Add(t.Id,string.IsNullOrEmpty(t.Owner)?null:t.Owner);foreach(var e in s.Events)events.Add(e);Allegiance=string.IsNullOrEmpty(s.Allegiance)?null:s.Allegiance;Changed?.Invoke();}
 }
}