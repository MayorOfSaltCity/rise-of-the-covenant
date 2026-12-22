using NUnit.Framework;
namespace Covenant.Animation.Tests {public sealed class VisemeTests {
 [TestCase(0f,0f)][TestCase(1f,.8f)][TestCase(1.5f,.8f)][TestCase(2f,0f)]
 public void CueUsesHalfOpenInterval(float time,float expected){Assert.AreEqual(expected,VisemeTrack.WeightAt(new VisemeTrack.Cue{Start=1,End=2,Weight=.8f},time));}
 }}