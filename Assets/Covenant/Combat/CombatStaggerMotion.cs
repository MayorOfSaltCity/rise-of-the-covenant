using UnityEngine;
using Covenant.Characters;
namespace Covenant.Combat {
 public sealed class CombatStaggerMotion:MonoBehaviour,IMotionSource {
 [SerializeField] Combatant actor;[SerializeField] MonoBehaviour source;
 public MotionIntent ReadMotion(){if(actor==null||!actor.Active||actor.Staggered||!(source is IMotionSource input)||ReferenceEquals(source,this))return default;var intent=input.ReadMotion();return new MotionIntent(intent.Move*(1-actor.Injury*.5f),intent.Run,intent.Sprint,intent.Jump);}
 }
}