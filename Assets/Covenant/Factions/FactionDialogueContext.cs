using UnityEngine;
namespace Covenant.Factions {
 public sealed class FactionDialogueContext:MonoBehaviour {
 [SerializeField] FactionDirector director;[SerializeField] FactionRules rules;[SerializeField] string faction;
 public string Context(){if(director==null||rules==null)return "";return "Faction: "+faction+"; disposition: "+rules.DialogueDisposition(faction)+"; reputation: "+director.Reputation(faction)+"; player allegiance: "+(director.Allegiance??"none");}
 }
}