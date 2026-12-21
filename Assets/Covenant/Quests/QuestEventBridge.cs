using UnityEngine;
namespace Covenant.Quests {
 public interface IQuestClock {double WorldSeconds{get;}}
 public sealed class QuestEventBridge:MonoBehaviour {
 [SerializeField] QuestJournal journal;
 public bool Defeated(string generationId,string target)=>Report("defeat:"+generationId,ObjectiveKind.Defeat,target,1);
 public bool Collected(string transactionId,string item,int quantity)=>Report("collect:"+transactionId,ObjectiveKind.Collect,item,quantity);
 public bool Talked(string conversationId,string npc)=>Report("talk:"+conversationId,ObjectiveKind.Talk,npc,1);
 public bool Visited(string visitId,string region)=>Report("visit:"+visitId,ObjectiveKind.Visit,region,1);
 public bool Interacted(string interactionId,string target)=>Report("interact:"+interactionId,ObjectiveKind.Interact,target,1);
 public bool WorldEvent(string eventId,string target)=>Report("world:"+eventId,ObjectiveKind.WorldEvent,target,1);
 bool Report(string id,ObjectiveKind kind,string target,int count)=>journal!=null&&journal.Report(id,kind,target,count);
 }
}