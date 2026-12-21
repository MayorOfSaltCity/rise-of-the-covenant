using NUnit.Framework;
using UnityEngine;
namespace Covenant.Climate.Tests {
 public sealed class ClimateTests {
 ClimateProfile profile;
 [SetUp]public void Setup(){profile=ScriptableObject.CreateInstance<ClimateProfile>();profile.Id="test";}
 [TearDown]public void Cleanup()=>Object.DestroyImmediate(profile);
 [Test]public void Deterministic(){var a=ClimateSimulation.Evaluate(profile,123456,42);var b=ClimateSimulation.Evaluate(profile,123456,42);Assert.AreEqual(a,b);}
 [Test]public void DryRegion(){profile.WetProbability=0;Assert.AreEqual(Precipitation.None,ClimateSimulation.Evaluate(profile,0,1).Precipitation);}
 [Test]public void ColdPrecipitation(){profile.WetProbability=1;profile.MeanTemperature=-30;Assert.AreEqual(Precipitation.Snow,ClimateSimulation.Evaluate(profile,0,1).Precipitation);}
 [Test]public void SeasonProgresses(){Assert.AreEqual(Season.Summer,ClimateSimulation.Evaluate(profile,90*86400d,1).Season);}
 }
}