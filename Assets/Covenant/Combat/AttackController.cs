using System.Collections.Generic;
using UnityEngine;
using Covenant.Characters.Actions;
namespace Covenant.Combat {
 public sealed class AttackController:MonoBehaviour {
 [SerializeField] Combatant actor; [SerializeField] MonoBehaviour emotionSource; AttackModifiers modifiers; float aimOffset;
 [SerializeField] WeaponDefinition weapon,unarmed;
 [SerializeField] Animator animator;
 [SerializeField] Transform strikeOrigin;
 [SerializeField] LayerMask targets,obstacles;
 readonly Collider[] hits=new Collider[32];
 readonly HashSet<Combatant> struck=new HashSet<Combatant>();
 AttackDefinition attack,queued; AttackDefinition[] phaseAbilities; int chainIndex; public void SetPhaseAbilities(AttackDefinition[] abilities){Cancel();phaseAbilities=abilities;} public void ClearPhaseAbilities(){Cancel();phaseAbilities=null;}float clock;bool hit;
 CombatEmotion ResolveEmotion(){if(emotionSource is ICombatEmotionSource configured)return configured.ReadEmotion();foreach(var component in GetComponents<MonoBehaviour>())if(component is ICombatEmotionSource source){emotionSource=component;return source.ReadEmotion();}return default;} public bool Busy=>attack!=null;
 Combatant intendedTarget; bool nonlethal;
 public void ConfigurePopulation(Combatant owner,Combatant target,bool restraint=false){actor=owner;intendedTarget=target;nonlethal=restraint;targets=~0;}
 public void Equip(WeaponDefinition value){Cancel();weapon=value;}
 public bool Light(){var w=weapon!=null?weapon:unarmed;if(phaseAbilities!=null){if(phaseAbilities.Length==0)return false;return Request(phaseAbilities[chainIndex++%phaseAbilities.Length]);}if(w==null)return false;if(Busy&&w.Chain!=null&&w.Chain.Length>0)return Request(w.Chain[chainIndex++%w.Chain.Length]);chainIndex=0;return Request(w.Light);}
 public bool Request(AttackDefinition value){if(value==null)return false;if(!Busy)return Begin(value);if(!hit||queued!=null)return false;queued=value;return true;}
 public bool Heavy()=>phaseAbilities!=null?Light():Request((weapon!=null?weapon:unarmed)?.Heavy);
 public bool Begin(AttackDefinition value){
 if(value==null||(phaseAbilities!=null&&System.Array.IndexOf(phaseAbilities,value)<0)||Busy||actor==null||!actor.Active||actor.Staggered||!actor.Actions.State.TryBody(BodyAction.Attacking))return false;
 modifiers=CombatFerocity.Evaluate(ResolveEmotion());aimOffset=CombatFerocity.AimOffset(modifiers,Random.Range(-1f,1f));if(!actor.Actions.Condition.Spend(value.Stamina*modifiers.Stamina)){actor.Actions.State.TryBody(BodyAction.None);return false;}
 attack=value;clock=0;hit=false;if(animator!=null&&!string.IsNullOrEmpty(value.AnimationTrigger))animator.SetTrigger(value.AnimationTrigger);return true;
 }
 void Update(){if(!Busy)return;if(!actor.Active||actor.Actions.State.Body!=BodyAction.Attacking){Cancel();return;}clock+=Time.deltaTime;if(!hit&&clock>=attack.Windup){hit=true;Strike();}if(clock>=attack.Windup+attack.Recovery*modifiers.Recovery){var next=queued;Cancel();if(next!=null)Begin(next);}}
 void Strike(){
 var origin=strikeOrigin==null?transform.position+Vector3.up:strikeOrigin.position;
 var end=origin+Quaternion.AngleAxis(aimOffset,Vector3.up)*transform.forward*attack.Reach;
 int count=Physics.OverlapCapsuleNonAlloc(origin,end,attack.Radius,hits,targets,QueryTriggerInteraction.Ignore);struck.Clear();
 for(int i=0;i<count;i++){var target=hits[i].GetComponentInParent<Combatant>();if(target==null||target==actor||(intendedTarget!=null&&target!=intendedTarget)||struck.Contains(target))continue;if(Physics.Linecast(origin,hits[i].ClosestPoint(origin),obstacles,QueryTriggerInteraction.Ignore))continue;struck.Add(target);float damage=attack.Damage*modifiers.Damage;if(nonlethal)damage=Mathf.Min(damage,Mathf.Max(0,target.Health-10));if(damage>0)target.Receive(actor,damage,attack.Penetration);}
 }
 public void Cancel(){attack=null;queued=null;if(actor!=null&&actor.Actions.State.Body==BodyAction.Attacking)actor.Actions.State.TryBody(BodyAction.None);}
 void OnDisable(){Cancel();}
 }
}