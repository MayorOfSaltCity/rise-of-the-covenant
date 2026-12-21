using NUnit.Framework;
namespace Covenant.Performance.Tests {public sealed class BudgetTests {
 [Test]public void SlowHighDropsToBalanced(){Assert.AreEqual(PerformanceTier.Balanced,PerformancePolicy.Evaluate(PerformanceTier.High,45,1,true,false,false));}
 [Test]public void LowTierLimitsTokens(){Assert.Less(PerformancePolicy.InferenceTokens(PerformanceTier.Low),PerformancePolicy.InferenceTokens(PerformanceTier.High));}
 }}