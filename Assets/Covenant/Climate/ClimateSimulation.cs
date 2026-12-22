using System;
using UnityEngine;
namespace Covenant.Climate {
 public static class ClimateSimulation {
 public static WeatherState Evaluate(ClimateProfile profile,double seconds,int seed,int daysPerSeason=90){
 if(profile==null||seconds<0||double.IsNaN(seconds)||double.IsInfinity(seconds)||daysPerSeason<1)throw new ArgumentException();
 double day=seconds/86400;float hour=(float)(seconds/3600%24);double year=daysPerSeason*4.0;var season=(Season)(int)(day%year/daysPerSeason);
 long period=(long)(seconds/(Math.Max(1,profile.WeatherIntervalHours)*3600));int hash=seed;unchecked{foreach(char c in profile.Id??"")hash=hash*31+c;hash=hash*31+(int)period;hash=hash*31+(int)(period>>32);}
 var random=new System.Random(hash);float temperature=profile.MeanTemperature+profile.SeasonalAmplitude*(float)Math.Sin(2*Math.PI*(day/year-.125))+profile.DailyAmplitude*Mathf.Cos((hour-15)*Mathf.PI/12);
 bool wet=random.NextDouble()<Mathf.Clamp01(profile.WetProbability);float intensity=wet?(float)(.15+.85*random.NextDouble()):0;
 return new WeatherState{Hour=hour,Season=season,Temperature=temperature,WindSpeed=Mathf.Max(0,profile.MeanWind*(float)(.5+random.NextDouble())),WindDirection=(float)(360*random.NextDouble()),Intensity=intensity,CloudCover=wet?Mathf.Lerp(.65f,1,intensity):(float)(random.NextDouble()*.5),Precipitation=wet?(temperature<=profile.SnowThreshold?Precipitation.Snow:Precipitation.Rain):Precipitation.None};
 }
 }
}