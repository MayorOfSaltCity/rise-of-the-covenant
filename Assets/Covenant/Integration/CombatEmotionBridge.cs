using System;
using UnityEngine;
using Covenant.Combat;
using Covenant.WorldMemory;
namespace Covenant.Integration {
 public sealed class CombatEmotionBridge:MonoBehaviour,ICombatEmotionSource,ICombatAssessmentSource {
 [SerializeField] CombatMemoryBridge memory;
 [SerializeField] Combatant actor;
 [SerializeField] CombatTargeting targeting;
 [SerializeField] CombatObservation identity;
 [SerializeField,Range(0,1)] float discipline=.5f,escapeOpportunity=.5f,support;
 [SerializeField,Min(.05f)] float interval=.25f;
 PersonalityProfile personality; EmotionalState emotion; CombatEmotion current;
 bool bound;float next,last;Combatant opponent;
 public bool CanEscape=>escapeOpportunity>.5f;
 public bool AllyThreatened{get;private set;}
 public void Bind(PersonalityProfile profile){personality=profile;bound=true;last=Time.time;next=last;}
 public void SetSituation(float escape,float allies,bool threatened){escapeOpportunity=Mathf.Clamp01(escape);support=Mathf.Clamp01(allies);AllyThreatened=threatened;}
 public void SetOpponent(Combatant value){opponent=value;}
 void Update(){if(!bound||Time.timeScale==0||Time.time<next)return;Refresh(targeting!=null?targeting.Target:opponent);}
 void Refresh(Combatant target){
 if(!bound||memory==null||memory.World==null||identity==null||actor==null||!actor.Active)return;
 var other=target==null?null:target.GetComponent<CombatObservation>();
 float now=Time.time;float dt=Mathf.Max(0,now-last);last=now;next=now+interval;
 float danger=target!=null&&target.Active?Mathf.Clamp01(target.Health/Mathf.Max(1,actor.Health)*.5f):0;
 var context=new SituationalContext(danger,actor.Actions.Condition.Stamina/100,escapeOpportunity,support);
 emotion=memory.World.Evaluate(identity.Identity,other==null?identity.Identity:other.Identity,QuestWorldClock.SimulationTimestamp,dt,context);
 Apply(emotion,personality);
 }
 public void Apply(EmotionalState value,PersonalityProfile profile){emotion=value;current=new CombatEmotion(value.Anger,value.Fear,value.Grief,profile.Impulsivity,discipline);}
 public CombatEmotion ReadEmotion()=>current;
 public CombatAssessment Assess(Combatant target){opponent=target;if(Time.time>=next)Refresh(target);float threat=target==null?0:Mathf.Clamp01(target.Health/Mathf.Max(1,actor.Health)*.5f);return new CombatAssessment(emotion.Fear,emotion.Anger,personality.Courage,personality.Attachment,threat,actor.Health/100,actor.Actions.Condition.Stamina/100);}
 }
}