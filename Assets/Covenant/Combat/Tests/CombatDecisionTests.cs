using NUnit.Framework;
namespace Covenant.Combat.Tests {
 public class CombatDecisionTests {
 [Test] public void CorneredFrightenedCombatantSurrenders(){Assert.AreEqual(CombatChoice.Surrender,CombatDecision.Choose(new CombatAssessment(1,0,0,0,1,.1f,.5f),true,false,false));}
 [Test] public void ThreatenedAllyCanTriggerProtection(){Assert.AreEqual(CombatChoice.Protect,CombatDecision.Choose(new CombatAssessment(0,0,1,1,0,1,1),true,true,true));}
 [Test] public void ExhaustedCombatantDefends(){Assert.AreEqual(CombatChoice.Defend,CombatDecision.Choose(new CombatAssessment(0,0,1,0,0,1,.1f),true,true,false));}
 }
}