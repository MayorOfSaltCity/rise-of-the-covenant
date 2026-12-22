using NUnit.Framework;
namespace Covenant.Performance.Tests {public sealed class PerformanceTests {
 [Test]public void MemoryPressureForcesLow(){Assert.AreEqual(PerformanceTier.Low,PerformancePolicy.Evaluate(PerformanceTier.High,10,1,true,true,false));}
 [Test]public void ThermalPressureForcesLow(){Assert.AreEqual(PerformanceTier.Low,PerformancePolicy.Evaluate(PerformanceTier.High,10,1,true,false,true));}
 [Test]public void LowBatteryForcesLow(){Assert.AreEqual(PerformanceTier.Low,PerformancePolicy.Evaluate(PerformanceTier.High,10,.1f,false,false,false));}
 [Test]public void UnknownBatteryIsNotEmpty(){Assert.AreEqual(PerformanceTier.Balanced,PerformancePolicy.Evaluate(PerformanceTier.Balanced,25,-1,false,false,false));}
 }}