using System.Collections.Generic;
using UnityEngine;
using Covenant.Characters.Actions;
namespace Covenant.Combat {
 public sealed class AttackController:MonoBehaviour {
 [SerializeField] Combatant actor;
 [SerializeField] WeaponDefinition weapon,unarmed;
 [SerializeField] Animator animator;
 [SerializeField] Transform strikeOrigin;
 [SerializeField] LayerMask targets,obstacles;
 readonly Collider[] hits=new Collider[32];
 readonly HashSet<Combatant> struck=new HashSet<Combatant>();
 AttackDefinition attack;float clock;bool hit;
 public bool Busy=>attack!=null;
 public void Equip(WeaponDefinition value){if(!Busy)weapon=value;}
 public bool Light()=>Begin((weapon!=null?weapon:unarmed)?.Light);
 public bool Heavy()=>Begin((weapon!=null?weapon:unarmed)?.Heavy);
 public bool Begin(AttackDefinition value){
 if(value==null||Busy||actor==null||!actor.Active||!actor.Actions.State.TryBody(BodyAction.Attacking))return false;
 if(!actor.Actions.Condition.Spend(value.Stamina)){actor.Actions.State.TryBody(BodyAction.None);return false;}
 attack=value;clock=0;hit=false;if(animator!=null&&!string.IsNullOrEmpty(value.AnimationTrigger))animator.SetTrigger(value.AnimationTrigger);return true;
 }
 void Update(){if(!Busy)return;if(!actor.Active||actor.Actions.State.Body!=BodyAction.Attacking){Cancel();return;}clock+=Time.deltaTime;if(!hit&&clock>=attack.Windup){hit=true;Strike();}if(clock>=attack.Windup+attack.Recovery)Cancel();}
 void Strike(){
 var origin=strikeOrigin==null?transform.position:strikeOrigin.position;
 var end=origin+transform.forward*attack.Reach;
 int count=Physics.OverlapCapsuleNonAlloc(origin,end,attack.Radius,hits,targets,QueryTriggerInteraction.Ignore);struck.Clear();
 for(int i=0;i<count;i++){var target=hits[i].GetComponentInParent<Combatant>();if(target==null||target==actor||!struck.Add(target))continue;if(Physics.Linecast(origin,hits[i].ClosestPoint(origin),obstacles,QueryTriggerInteraction.Ignore))continue;target.Receive(actor,attack.Damage,attack.Penetration);}
 }
 public void Cancel(){attack=null;if(actor!=null&&actor.Actions.State.Body==BodyAction.Attacking)actor.Actions.State.TryBody(BodyAction.None);}
 void OnDisable(){Cancel();}
 }
}