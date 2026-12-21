using UnityEngine;
namespace Covenant.Factions {
 public sealed class FactionCrime:MonoBehaviour,Covenant.Combat.ICombatConsequence {
 [SerializeField] FactionDirector director;[SerializeField] Covenant.Combat.Combatant player;
 public void Hit(Covenant.Combat.Combatant attacker,Covenant.Combat.Combatant victim,float damage,bool defeated){if(player==null||attacker!=player||victim==null||damage<=0||victim.Rank!=Covenant.Combat.CombatRank.Civilian)return;var id=System.Guid.NewGuid().ToString();if(defeated)CivilianCasualty(id,victim.Faction);else Assault(id,victim.Faction);}[SerializeField,Min(0)]int assaultPenalty=5,theftPenalty=10,civilianPenalty=30;
 public bool Assault(string eventId,string faction)=>director!=null&&director.Apply("assault:"+eventId,faction,-assaultPenalty);
 public bool Theft(string eventId,string faction)=>director!=null&&director.Apply("theft:"+eventId,faction,-theftPenalty);
 public bool CivilianCasualty(string eventId,string faction)=>director!=null&&director.Apply("civilian:"+eventId,faction,-civilianPenalty);
 }
}