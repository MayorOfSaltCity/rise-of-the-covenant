using UnityEngine;
using Covenant.Quests;
namespace Covenant.Factions {
 public sealed class FactionQuestAccess:MonoBehaviour,QuestGiver.IQuestAccess {
 [System.Serializable]public sealed class Requirement {public string QuestId,Faction;[Range(-100,100)]public int Minimum;}
 [SerializeField] FactionRules rules;[SerializeField] Requirement[] requirements;
 public bool Allowed(string questId){foreach(var r in requirements??System.Array.Empty<Requirement>())if(r!=null&&r.QuestId==questId&&(rules==null||!rules.Access(r.Faction,r.Minimum)))return false;return true;}
 }
}