using NUnit.Framework;
using Covenant.Characters.Actions;
namespace Covenant.Characters.Tests {
 public class ActionTests {
 [Test] public void WalkingAndListeningCanCoexist(){var a=new ActionCoordinator();Assert.IsTrue(a.TrySpeech(SpeechAction.Listening));Assert.IsTrue(a.CanMove);}
 [Test] public void EatingBlocksSpeech(){var a=new ActionCoordinator();Assert.IsTrue(a.TryBody(BodyAction.Eating));Assert.IsFalse(a.TrySpeech(SpeechAction.Speaking));}
 [Test] public void SleepRequiresProneAndSilence(){var a=new ActionCoordinator();Assert.IsFalse(a.TryBody(BodyAction.Sleeping));Assert.IsTrue(a.TryPosture(Posture.Prone));Assert.IsTrue(a.TryBody(BodyAction.Sleeping));Assert.IsFalse(a.TrySpeech(SpeechAction.Shouting));}
 [Test] public void NutritionAndStaminaBounded(){var c=new PhysicalCondition();c.Advance(10,2,3,1,-20);Assert.AreEqual(0,c.Stamina);c.Nourish(100,100);Assert.AreEqual(0,c.Hunger);Assert.AreEqual(0,c.Thirst);Assert.IsFalse(c.Spend(1));}
 }
}