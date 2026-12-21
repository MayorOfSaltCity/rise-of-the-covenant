using UnityEngine;
using Covenant.Combat;
using Covenant.WorldMemory;
namespace Covenant.Integration {
 public sealed class CombatEmotionBridge:MonoBehaviour,ICombatEmotionSource {
 [SerializeField,Range(0,1)] float discipline=.5f;
 CombatEmotion current;
 public void Apply(EmotionalState emotion,PersonalityProfile personality){current=new CombatEmotion(emotion.Anger,emotion.Fear,emotion.Grief,personality.Impulsivity,discipline);}
 public CombatEmotion ReadEmotion()=>current;
 }
}