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
 [Test]public void StableAtmosphereShapesACommonThermalColumn(){
   var weather=new WeatherState{Hour=12,Temperature=18,CloudCover=.25f};
   var atmosphere=new AtmosphericColumn(weather);var source=new Vector3(600,128,1624);
   Assert.Greater(atmosphere.PressureAtHeight(0),atmosphere.PressureAtHeight(200));
   Assert.Greater(atmosphere.ThermalAirflow(source+Vector3.up*10,source,17,5).y,10);
   var top=source+Vector3.up*atmosphere.InversionHeight+Vector3.right*20;
   var spread=atmosphere.ThermalAirflow(top,source,17,5);
   Assert.Greater(spread.x,2);Assert.Less(spread.y,0);
   Assert.Less(atmosphere.ThermalAirflow(top+Vector3.up*20,source,17,5).y,0);
   var night=new AtmosphericColumn(new WeatherState{Hour=0,Temperature=18,CloudCover=.25f});
   Assert.Greater(atmosphere.InversionHeight,night.InversionHeight);
 }
 [Test]public void SeasonProgresses(){Assert.AreEqual(Season.Summer,ClimateSimulation.Evaluate(profile,90*86400d,1).Season);}
 }
}