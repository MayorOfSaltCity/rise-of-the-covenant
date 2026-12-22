using UnityEngine;
using Covenant.Quests;
namespace Covenant.Factions {
 public sealed class FactionQuestBinding:MonoBehaviour {
 [System.Serializable]public sealed class Consequence {public string QuestId,OutcomeId,FactionId;public int ReputationDelta;}
 [SerializeField] QuestJournal journal;[SerializeField] FactionDirector factions;[SerializeField] Consequence[] consequences;
 void OnEnable(){if(journal==null)journal=QuestJournal.Instance;if(journal!=null)journal.Changed+=Refresh;Refresh();}
 void OnDisable(){if(journal!=null)journal.Changed-=Refresh;}
 static bool Matches(string expected,string actual)=>expected==actual||(expected=="unsuccessful:*"&&actual!=null&&actual.StartsWith("unsuccessful:",System.StringComparison.Ordinal));
 void Refresh(){if(journal==null||factions==null)return;foreach(var c in consequences??System.Array.Empty<Consequence>())if(c!=null&&journal.IsResolved(c.QuestId)&&Matches(c.OutcomeId,journal.Outcome(c.QuestId)))factions.Apply("quest:"+c.QuestId+":"+c.OutcomeId+":"+c.FactionId,c.FactionId,c.ReputationDelta);}
 }
}