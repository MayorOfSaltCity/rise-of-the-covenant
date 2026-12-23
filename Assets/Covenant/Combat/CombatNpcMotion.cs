using UnityEngine;
using UnityEngine.AI;
using Covenant.Characters;
namespace Covenant.Combat {
 public interface ICombatAssessmentSource {CombatAssessment Assess(Combatant opponent);bool CanEscape{get;}bool AllyThreatened{get;}}
 public sealed class CombatNpcMotion:MonoBehaviour,IMotionSource {
 [SerializeField] Combatant actor;
 [SerializeField] CombatTargeting targeting;
 [SerializeField] AttackController attacks;
 [SerializeField] MonoBehaviour assessmentSource;
 [SerializeField,Min(.1f)] float reach=1.5f,decisionInterval=.25f;
 [SerializeField] Transform protectedAlly; NavMeshPath path; float next;MotionIntent intent;
 // NavMeshPath allocates native Unity state, so construct it after serialization on the main thread.
 void Awake(){path=new NavMeshPath();}
 public MotionIntent ReadMotion(){
 if(actor==null||!actor.Active||actor.Staggered||Time.timeScale==0)return default;
 if(Time.time<next)return intent;next=Time.time+decisionInterval;intent=default;
 var target=targeting.Target;if(target==null)target=targeting.Acquire();if(target==null||!(assessmentSource is ICombatAssessmentSource source))return intent;
 var delta=target.transform.position-transform.position;delta.y=0;var choice=CombatDecision.Choose(source.Assess(target),delta.magnitude<=reach,source.CanEscape,source.AllyThreatened);
 var direction=Direction(target.transform.position);
 switch(choice){case CombatChoice.Approach:intent=new MotionIntent(direction,true,false,false);break;case CombatChoice.Attack:if(delta.sqrMagnitude>.01f)transform.rotation=Quaternion.LookRotation(delta);attacks.Light();break;case CombatChoice.Defend:actor.Defend(Defence.Block,.4f,3);break;case CombatChoice.Retreat:intent=new MotionIntent(-direction,true,true,false);break;case CombatChoice.Surrender:actor.Resolve(CombatOutcome.Surrendered);break;case CombatChoice.Protect:if(protectedAlly!=null)intent=new MotionIntent(Direction(Vector3.Lerp(protectedAlly.position,target.transform.position,.25f)),true,false,false);break;}return intent;
 }
 Vector2 Direction(Vector3 destination){if(NavMesh.CalculatePath(transform.position,destination,NavMesh.AllAreas,path)&&path.corners.Length>1)destination=path.corners[1];else return Vector2.zero;var d=destination-transform.position;return new Vector2(d.x,d.z).normalized;}
 }
}