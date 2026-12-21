using UnityEngine;
using Covenant.Combat;
namespace Covenant.Audio {
 public sealed class CombatSound:MonoBehaviour,ICombatConsequence {
 [SerializeField] SpatialAudioPool pool;[SerializeField] AudioClip hit,defeat;[SerializeField] MonoBehaviour next;
 public void Hit(Combatant attacker,Combatant victim,float damage,bool defeated){if(pool!=null&&victim!=null)pool.Play(defeated?defeat:hit,victim.transform.position,Mathf.Clamp01(.3f+damage/100),Mathf.Lerp(1.1f,.8f,Mathf.Clamp01(damage/50)));if(next!=this&&next is ICombatConsequence consequence)consequence.Hit(attacker,victim,damage,defeated);}
 }
}