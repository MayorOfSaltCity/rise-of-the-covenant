using UnityEngine;
using Covenant.Combat;
namespace Covenant.Navigation {
 public sealed class CombatTravelPolicy:MonoBehaviour,ITravelPolicy {
 [SerializeField] Combatant player;[SerializeField] CombatTargeting targeting;[SerializeField] LayerMask hostileLayers;[SerializeField,Min(1)]float radius=20;
 public bool CanTravel(string from,string to){if(player==null||!player.Active||player.Staggered||string.IsNullOrEmpty(from)||from==to||targeting!=null&&targeting.Target!=null)return false;foreach(var collider in Physics.OverlapSphere(player.transform.position,radius,hostileLayers)){var enemy=collider.GetComponentInParent<Combatant>();if(enemy!=null&&enemy!=player&&enemy.Active&&enemy.Faction!=player.Faction)return false;}return true;}
 }
}