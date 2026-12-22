using UnityEngine;
namespace Covenant.Combat {
 public sealed class CombatTargeting:MonoBehaviour {
 [SerializeField] Combatant actor;
 public interface IHostilityPolicy {bool Hostile(string from,string to);}
 [SerializeField] MonoBehaviour hostility;
 bool IsHostile(Combatant c)=>hostility is IHostilityPolicy rules?rules.Hostile(actor.Faction,c.Faction):c.Faction!=actor.Faction;
 [SerializeField] LayerMask targets;
 [SerializeField,Min(1)] float range=12;
 readonly Collider[] buffer=new Collider[64];
 public Combatant Target{get;private set;}
 public Combatant Acquire(){Target=null;float best=float.PositiveInfinity;int n=Physics.OverlapSphereNonAlloc(transform.position,range,buffer,targets);for(int i=0;i<n;i++){var c=buffer[i].GetComponentInParent<Combatant>();if(c==null||c==actor||!c.Active||!IsHostile(c))continue;float d=(c.transform.position-transform.position).sqrMagnitude;if(d<best){best=d;Target=c;}}return Target;}
 public void Clear(){Target=null;}
 void Update(){if(Target!=null&&(!IsHostile(Target)||!Target.Active||(Target.transform.position-transform.position).sqrMagnitude>range*range))Clear();}
 }
}