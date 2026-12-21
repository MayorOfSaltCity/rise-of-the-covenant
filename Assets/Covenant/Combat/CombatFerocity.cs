using UnityEngine;
namespace Covenant.Combat {
 public readonly struct CombatEmotion {
 public readonly float Anger,Fear,Grief,Impulsivity,Discipline;
 public CombatEmotion(float anger,float fear,float grief,float impulsivity,float discipline){Anger=Mathf.Clamp01(anger);Fear=Mathf.Clamp01(fear);Grief=Mathf.Clamp01(grief);Impulsivity=Mathf.Clamp01(impulsivity);Discipline=Mathf.Clamp01(discipline);}
 }
 public interface ICombatEmotionSource {CombatEmotion ReadEmotion();}
 public readonly struct AttackModifiers {
 public readonly float Damage,Stamina,Spread,Recovery;
 public AttackModifiers(float damage,float stamina,float spread,float recovery){Damage=damage;Stamina=stamina;Spread=spread;Recovery=recovery;}
 }
 public static class CombatFerocity {
 public static AttackModifiers Evaluate(CombatEmotion e){
 float arousal=Mathf.Clamp01(e.Anger*.65f+e.Fear*.25f+e.Grief*.1f);
 float control=Mathf.Clamp01((1-e.Discipline)*(.5f+.5f*e.Impulsivity));
 float ferocity=Mathf.Clamp01((e.Anger*.8f+e.Fear*.15f+e.Grief*.05f)*(.5f+.5f*control));
 return new AttackModifiers(1+.65f*ferocity,1+.5f*arousal,35*arousal*control,1+.4f*ferocity);
 }
 public static float AimOffset(AttackModifiers modifiers,float signedSample)=>modifiers.Spread*Mathf.Clamp(signedSample,-1,1);
 }
}