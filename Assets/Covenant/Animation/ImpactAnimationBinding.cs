using UnityEngine;
using Covenant.Combat;
namespace Covenant.Animation {
 public sealed class ImpactAnimationBinding:MonoBehaviour,ICombatConsequence {
 [SerializeField] ImpactDeformation deformation;[SerializeField] MonoBehaviour next;
 public void Hit(Combatant attacker,Combatant victim,float damage,bool defeated){if(deformation!=null)deformation.Impact(damage/30);if(next!=this&&next is ICombatConsequence c)c.Hit(attacker,victim,damage,defeated);}
 }
}