using UnityEngine;
namespace Covenant.Combat {
 public interface ICombatMemorySink {void Observe(string witness,string actor,string target,string location,string description,float severity);}
 public sealed class CombatObservation:MonoBehaviour {
 [SerializeField] string identity,location;
 [SerializeField] MonoBehaviour memorySink;
 [SerializeField] LayerMask witnesses,obstructions;
 [SerializeField] float radius=15;
 readonly Collider[] nearby=new Collider[64];
 readonly System.Collections.Generic.HashSet<string> seen=new System.Collections.Generic.HashSet<string>();
 public string Identity=>identity;
 public void RecordHit(Combatant attacker,float damage){if(damage<=0)return;var origin=attacker.GetComponent<CombatObservation>();if(origin!=null)Record(origin.Identity,"Harm",Mathf.Clamp01(damage/100));}
 public void RecordOutcome(CombatOutcome outcome){Record(identity,outcome.ToString(),1);}
 void Record(string actor,string description,float severity){
 if(!(memorySink is ICombatMemorySink sink)||string.IsNullOrWhiteSpace(identity)||string.IsNullOrWhiteSpace(actor))return;
 seen.Clear();seen.Add(identity);sink.Observe(identity,actor,identity,location,description,severity);
 int count=Physics.OverlapSphereNonAlloc(transform.position,radius,nearby,witnesses);
 for(int i=0;i<count;i++){var w=nearby[i].GetComponentInParent<CombatObservation>();if(w==null||string.IsNullOrWhiteSpace(w.Identity)||seen.Contains(w.Identity)||Physics.Linecast(w.transform.position,transform.position,obstructions,QueryTriggerInteraction.Ignore))continue;seen.Add(w.Identity);sink.Observe(w.Identity,actor,identity,location,description,severity);}
 }
 }
}