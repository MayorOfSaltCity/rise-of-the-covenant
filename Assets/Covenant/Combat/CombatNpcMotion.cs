using UnityEngine;
using Covenant.Characters;
namespace Covenant.Combat {
 public interface ICombatAssessmentSource {CombatAssessment Assess(Combatant opponent);bool CanEscape{get;}bool AllyThreatened{get;}}
 public sealed class CombatNpcMotion:MonoBehaviour,IMotionSource {
 [SerializeField] Combatant actor;
 [SerializeField] CombatTargeting targeting;
 [SerializeField] AttackController attacks;
 [SerializeField] MonoBehaviour assessmentSource;
 [SerializeField,Min(.1f)] float reach=1.5f,decisionInterval=.25f;
 float next;MotionIntent intent;
 public MotionIntent ReadMotion(){
 if(actor==null||!actor.Active||Time.timeScale==0)return default;
 if(Time.time<next)return intent;next=Time.time+decisionInterval;intent=default;
 var target=targeting.Target;if(target==null)target=targeting.Acquire();if(target==null||!(assessmentSource is ICombatAssessmentSource source))return intent;
 var delta=target.transform.position-transform.position;delta.y=0;var choice=CombatDecision.Choose(source.Assess(target),delta.magnitude<=reach,source.CanEscape,source.AllyThreatened);
 var direction=new Vector2(delta.x,delta.z).normalized;
 switch(choice){case CombatChoice.Approach:intent=new MotionIntent(direction,true,false,false);break;case CombatChoice.Attack:if(delta.sqrMagnitude>.01f)transform.rotation=Quaternion.LookRotation(delta);attacks.Light();break;case CombatChoice.Defend:actor.Defend(Defence.Block,.4f,3);break;case CombatChoice.Retreat:intent=new MotionIntent(-direction,true,true,false);break;case CombatChoice.Surrender:actor.Resolve(CombatOutcome.Surrendered);break;case CombatChoice.Protect:intent=new MotionIntent(direction,true,false,false);break;}return intent;
 }
 }
}