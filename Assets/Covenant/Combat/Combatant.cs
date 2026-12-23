using UnityEngine;
using Covenant.Characters.Actions;
namespace Covenant.Combat {
 public interface ICombatConsequence {void Hit(Combatant attacker,Combatant victim,float damage,bool defeated);}
 public enum CombatRank { Creep,Civilian,Trained,Elite,MiniBoss,Boss }
 public enum CombatOutcome { Active,Defeated,Surrendered,Escaped }
 public enum Defence { None,Block,Parry,Dodge }
 public sealed class Combatant:MonoBehaviour {
 [SerializeField] CharacterActions actions;
 [SerializeField] MonoBehaviour consequence;
 [SerializeField] CombatRank rank;
 [SerializeField] string faction;
 [SerializeField] ArmourDefinition armour;
 public CharacterActions Actions=>actions;
 public void ConfigurePopulation(CharacterActions condition,CombatRank initialRank,string civilFaction){if(actions!=null&&actions!=condition)throw new System.InvalidOperationException("Combatant already configured");actions=condition;rank=initialRank;faction=civilFaction;}
 public CombatRank Rank=>rank;
 public event System.Action<Combatant,Combatant,float,bool> DamageReceived;
 public string Faction=>faction;
 public CombatOutcome Outcome {get;private set;}
 public Defence Defence {get;private set;}
 float? equipmentReduction;public void SetEquipmentReduction(float value){equipmentReduction=Mathf.Clamp01(value);}
 public float Health=>actions.Condition.Health;
 public bool Active=>actions!=null&&actions.Condition.Conscious&&Outcome==CombatOutcome.Active;
 float defenceUntil,staggerUntil; public float Injury{get;private set;} public bool Staggered=>Time.time<staggerUntil; public void Stagger(float seconds){if(!Active)return;staggerUntil=Mathf.Max(staggerUntil,Time.time+seconds);ClearDefence();actions.Cancel();}
 public bool Defend(Defence kind,float duration,float cost){
 if(!Active||Staggered||kind==Defence.None||Defence!=Defence.None||!actions.State.TryBody(BodyAction.Defending))return false;
 if(!actions.Condition.Spend(cost)){actions.State.TryBody(BodyAction.None);return false;}
 Defence=kind;defenceUntil=Time.time+Mathf.Max(.01f,duration);return true;
 }
 void Update(){if(Defence!=Defence.None&&Time.time>=defenceUntil)ClearDefence();}
 void ClearDefence(){Defence=Defence.None;if(actions.State.Body==BodyAction.Defending)actions.State.TryBody(BodyAction.None);}
 public float Receive(Combatant attacker,float damage,float penetration){
 if(!Active||attacker==null||attacker==this||!attacker.Active)return 0;
 var direction=attacker.transform.position-transform.position;
 bool facing=Vector3.Dot(transform.forward,direction.normalized)>=0;
 if(Defence==Defence.Dodge)return 0;if(facing&&Defence==Defence.Parry){attacker.Stagger(.4f);return 0;}
 float reduction=Mathf.Clamp01((equipmentReduction??(armour==null?0:armour.Reduction))-penetration);
 float amount=Mathf.Max(0,damage)*(1-reduction)*(facing&&Defence==Defence.Block?.25f:1);
 float before=Health;actions.Condition.Damage(amount);
 Injury=Mathf.Clamp01(Injury+(before-Health)/100f);if(amount>=20&&actions.Condition.Conscious)Stagger(.3f);GetComponent<CombatObservation>()?.RecordHit(attacker,before-Health);if(!actions.Condition.Conscious)Resolve(CombatOutcome.Defeated);
 if(before>Health){(consequence as ICombatConsequence)?.Hit(attacker,this,before-Health,!actions.Condition.Conscious);DamageReceived?.Invoke(attacker,this,before-Health,!actions.Condition.Conscious);}
 return before-Health;
 }
 public void RestoreOutcome(CombatOutcome outcome,float injury){actions.Cancel();ClearDefence();staggerUntil=0;Outcome=outcome;Injury=Mathf.Clamp01(injury);}
 public bool Resolve(CombatOutcome result){if(Outcome!=CombatOutcome.Active||result==CombatOutcome.Active)return false;Outcome=result;GetComponent<CombatObservation>()?.RecordOutcome(result);ClearDefence();actions.Cancel();return true;}
 }
}