using NUnit.Framework;
namespace Covenant.Combat.Tests {
 public class FerocityTests {
 [Test] public void AngerRaisesDamageAndSpread(){var a=CombatFerocity.Evaluate(new CombatEmotion(0,0,0,1,0));var b=CombatFerocity.Evaluate(new CombatEmotion(1,0,0,1,0));Assert.Greater(b.Damage,a.Damage);Assert.Greater(b.Spread,a.Spread);}
 [Test] public void DisciplinePreservesPrecision(){var a=CombatFerocity.Evaluate(new CombatEmotion(1,0,0,1,0));var b=CombatFerocity.Evaluate(new CombatEmotion(1,0,0,1,1));Assert.Less(b.Spread,a.Spread);}
 [Test] public void CalmAttackIsUnmodified(){var a=CombatFerocity.Evaluate(default);Assert.AreEqual(1,a.Damage);Assert.AreEqual(0,a.Spread);}
 }
}