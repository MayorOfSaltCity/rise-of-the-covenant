using UnityEngine;
using Covenant.Characters.Actions;
namespace Covenant.Combat {
 public enum CombatRank { Creep,Civilian,Trained,Elite,MiniBoss,Boss }
 public enum CombatOutcome { Active,Defeated,Surrendered,Escaped }
 public enum Defence { None,Block,Parry,Dodge }
 public sealed class Combatant:MonoBehaviour {
 [SerializeField] CharacterActions actions;
 [SerializeField] CombatRank rank;
 [SerializeField] string faction;
 [SerializeField] ArmourDefinition armour;
 public CharacterActions Actions=>actions;
 public CombatRank Rank=>rank;
 public string Faction=>faction;
 public CombatOutcome Outcome {get;private set;}
 public Defence Defence {get;private set;}
 public float Health=>actions.Condition.Health;
 public bool Active=>actions!=null&&actions.Condition.Conscious&&Outcome==CombatOutcome.Active;
 float defenceUntil;
 public bool Defend(Defence kind,float duration,float cost){
 if(!Active||kind==Defence.None||Defence!=Defence.None||!actions.State.TryBody(BodyAction.Defending))return false;
 if(!actions.Condition.Spend(cost)){actions.State.TryBody(BodyAction.None);return false;}
 Defence=kind;defenceUntil=Time.time+Mathf.Max(.01f,duration);return true;
 }
 void Update(){if(Defence!=Defence.None&&Time.time>=defenceUntil)ClearDefence();}
 void ClearDefence(){Defence=Defence.None;if(actions.State.Body==BodyAction.Defending)actions.State.TryBody(BodyAction.None);}
 public float Receive(Combatant attacker,float damage,float penetration){
 if(!Active||attacker==null||attacker==this||!attacker.Active)return 0;
 var direction=attacker.transform.position-transform.position;
 bool facing=Vector3.Dot(transform.forward,direction.normalized)>=0;
 if(Defence==Defence.Dodge||(facing&&Defence==Defence.Parry))return 0;
 float reduction=armour==null?0:Mathf.Clamp01(armour.Reduction-penetration);
 float amount=Mathf.Max(0,damage)*(1-reduction)*(facing&&Defence==Defence.Block?.25f:1);
 float before=Health;actions.Condition.Damage(amount);
 if(!actions.Condition.Conscious)Resolve(CombatOutcome.Defeated);
 return before-Health;
 }
 public bool Resolve(CombatOutcome result){if(Outcome!=CombatOutcome.Active||result==CombatOutcome.Active)return false;Outcome=result;ClearDefence();actions.Cancel();return true;}
 }
}