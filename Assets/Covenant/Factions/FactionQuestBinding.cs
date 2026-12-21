using UnityEngine;
using Covenant.Quests;
namespace Covenant.Factions {
 public sealed class FactionQuestBinding:MonoBehaviour {
 [System.Serializable]public sealed class Consequence {public string QuestId,OutcomeId,FactionId;public int ReputationDelta;}
 [SerializeField] QuestJournal journal;[SerializeField] FactionDirector factions;[SerializeField] Consequence[] consequences;
 void OnEnable(){if(journal==null)journal=QuestJournal.Instance;if(journal!=null)journal.Changed+=Refresh;Refresh();}
 void OnDisable(){if(journal!=null)journal.Changed-=Refresh;}
 void Refresh(){if(journal==null||factions==null)return;foreach(var c in consequences??System.Array.Empty<Consequence>())if(c!=null&&journal.Status(c.QuestId)==QuestStatus.Completed&&journal.Outcome(c.QuestId)==c.OutcomeId)factions.Apply("quest:"+c.QuestId+":"+c.OutcomeId+":"+c.FactionId,c.FactionId,c.ReputationDelta);}
 }
}