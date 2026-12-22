using NUnit.Framework;
namespace Covenant.Streaming.Tests {
 public sealed class SimulationDistanceTests {
 [TestCase(0,SimulationLevel.Full)][TestCase(30,SimulationLevel.Full)][TestCase(31,SimulationLevel.Reduced)][TestCase(100,SimulationLevel.Reduced)][TestCase(101,SimulationLevel.Abstract)]
 public void Classifies(float distance,SimulationLevel expected)=>Assert.AreEqual(expected,SimulationDistance.Classify(distance,30,100));
 }
}