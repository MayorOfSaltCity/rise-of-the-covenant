using UnityEngine;
using Covenant.Combat;
namespace Covenant.Animation {
 public sealed class CombatAnimationBinding:MonoBehaviour {
 [SerializeField] Combatant actor;[SerializeField] Animator animator;
 void Update(){if(actor==null||animator==null||!animator.isActiveAndEnabled)return;animator.SetBool("CombatActive",actor.Active);animator.SetBool("Staggered",actor.Staggered);animator.SetInteger("Defence",(int)actor.Defence);animator.SetInteger("Outcome",(int)actor.Outcome);}
 }
}