using System;
using UnityEngine;
using Covenant.Combat;
namespace Covenant.Cinematics {
 [Serializable] public sealed class CinematicActor {public string Id;public GameObject Object;public Combatant Combatant;}
 public sealed class CinematicWorldConditions:MonoBehaviour {
 [SerializeField] CinematicActor[] actors;
 public bool TryCheck(string condition,out bool result){result=false;var parts=condition.Split(':');if(parts.Length!=2)return false;foreach(var a in actors??Array.Empty<CinematicActor>()){if(a==null||a.Id!=parts[0])continue;switch(parts[1]){case "present":result=a.Object!=null&&a.Object.activeInHierarchy;return true;case "alive":result=a.Combatant!=null&&a.Combatant.Health>0;return true;case "active":result=a.Combatant!=null&&a.Combatant.Active;return true;case "surrendered":result=a.Combatant!=null&&a.Combatant.Outcome==CombatOutcome.Surrendered;return true;}}return false;}
 }
}