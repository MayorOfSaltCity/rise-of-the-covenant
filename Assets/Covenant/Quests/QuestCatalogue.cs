using System;
using System.Collections.Generic;
using UnityEngine;
namespace Covenant.Quests {
 public static class QuestCatalogue {
 [Serializable] public sealed class Row {
 public string Id,GiverId,Title,Description,Faction,Lore,MusicSource,ContinuationQuestId;
 public int MinimumLoyalty,MinimumLevel;
 public float DeadlineSeconds;
 public string[] Prerequisites,RequiredFlags,ForbiddenFlags;
 public bool RequiresUnlock;
 public QuestObjective[] Objectives;
 public QuestOutcome[] Outcomes;
 public QuestOutcome UnsuccessfulOutcome;
 }
 [Serializable] public sealed class Document {public Row[] Quests;}
 public static bool Valid(QuestDefinition d){
 if(d==null||string.IsNullOrWhiteSpace(d.Id)||string.IsNullOrWhiteSpace(d.Title)||string.IsNullOrWhiteSpace(d.Description)||string.IsNullOrWhiteSpace(d.Faction)||string.IsNullOrWhiteSpace(d.MusicSource)||d.Lore==null||d.Lore.Trim().Length<1024||d.MinimumLevel<0||d.DeadlineSeconds<0||float.IsNaN(d.DeadlineSeconds)||float.IsInfinity(d.DeadlineSeconds)||d.Objectives==null||d.Objectives.Length==0||d.Outcomes==null||d.Outcomes.Length==0)return false;
 var ids=new HashSet<string>();foreach(var o in d.Objectives)if(o==null||string.IsNullOrWhiteSpace(o.Id)||!ids.Add(o.Id)||string.IsNullOrWhiteSpace(o.Target)||o.Count<1||!Enum.IsDefined(typeof(ObjectiveKind),o.Kind))return false;
 ids.Clear();foreach(var o in d.Outcomes){if(o==null||string.IsNullOrWhiteSpace(o.Id)||!ids.Add(o.Id)||o.Gold<0)return false;foreach(var item in o.Items??Array.Empty<QuestReward>())if(item==null||string.IsNullOrWhiteSpace(item.ItemId)||item.Quantity<1)return false;}
 return true;
 }
 public static IEnumerable<QuestDefinition> Load(){
 var seen=new HashSet<string>(StringComparer.Ordinal);
 foreach(var asset in Resources.LoadAll<TextAsset>("Covenant/Quests")){
 Document doc;try{doc=JsonUtility.FromJson<Document>(asset.text);}catch(Exception e){Debug.LogError(asset.name+": "+e.Message);continue;}
 foreach(var row in doc?.Quests??Array.Empty<Row>()){
 if(row==null)continue;
 var d=ScriptableObject.CreateInstance<QuestDefinition>();
 d.Id=row.Id;d.GiverId=row.GiverId;d.Title=row.Title;d.Description=row.Description;d.Faction=row.Faction;d.Lore=row.Lore;d.MusicSource=row.MusicSource;d.MinimumLoyalty=row.MinimumLoyalty;d.MinimumLevel=row.MinimumLevel;d.DeadlineSeconds=row.DeadlineSeconds;d.Prerequisites=row.Prerequisites;d.RequiredFlags=row.RequiredFlags;d.ForbiddenFlags=row.ForbiddenFlags;d.RequiresUnlock=row.RequiresUnlock;d.Objectives=row.Objectives;d.Outcomes=row.Outcomes;d.UnsuccessfulOutcome=row.UnsuccessfulOutcome;d.ContinuationQuestId=row.ContinuationQuestId;
 if(!Valid(d)||!seen.Add(d.Id)){Debug.LogError("Invalid or duplicate quest: "+d.Id);UnityEngine.Object.Destroy(d);continue;}yield return d;
 }
 }
 }
 }
}
