using UnityEngine;
namespace Covenant.Combat {
 public enum CombatChoice { Approach,Attack,Defend,Retreat,Surrender,Protect }
 public readonly struct CombatAssessment {
 public readonly float Fear,Anger,Courage,Attachment,Threat,Health,Stamina;
 public CombatAssessment(float fear,float anger,float courage,float attachment,float threat,float health,float stamina){Fear=fear;Anger=anger;Courage=courage;Attachment=attachment;Threat=threat;Health=health;Stamina=stamina;}
 }
 public static class CombatDecision {
 public static CombatChoice Choose(CombatAssessment a,bool inReach,bool escape,bool allyThreatened){
 float danger=Mathf.Clamp01(a.Threat+a.Fear-a.Courage);
 if(a.Health<.2f&&danger>.65f)return escape?CombatChoice.Retreat:CombatChoice.Surrender;
 if(allyThreatened&&a.Attachment>.7f)return CombatChoice.Protect;
 if(danger>.8f&&escape)return CombatChoice.Retreat;
 if(a.Stamina<.2f||danger>a.Anger+.3f)return CombatChoice.Defend;
 return inReach?CombatChoice.Attack:CombatChoice.Approach;
 }
 }
}