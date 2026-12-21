using UnityEngine;
namespace Covenant.Factions {
 public sealed class FactionSettlementGate:MonoBehaviour {
 [SerializeField] FactionDirector director;[SerializeField] FactionRules rules;[SerializeField] string territory;[SerializeField,Range(-100,100)]int minimum=-19;
 [SerializeField] Collider barrier;
 void OnEnable(){if(director!=null)director.Changed+=Refresh;Refresh();}
 void OnDisable(){if(director!=null)director.Changed-=Refresh;}
 public bool Allowed(){if(director==null||rules==null)return false;var owner=director.Owner(territory);return string.IsNullOrEmpty(owner)||rules.Access(owner,minimum);}
 void Refresh(){if(barrier!=null)barrier.enabled=!Allowed();}
 }
}