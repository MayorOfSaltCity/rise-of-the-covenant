using UnityEngine;
namespace Covenant.Climate {
 public enum Season {Spring,Summer,Autumn,Winter}
 public enum Precipitation {None,Rain,Snow}
 [CreateAssetMenu(menuName="Covenant/Climate Profile")]
 public sealed class ClimateProfile:ScriptableObject {
 public string Id;
 public float MeanTemperature=18,SeasonalAmplitude=8,DailyAmplitude=5;
 [Range(0,1)]public float WetProbability=.25f;
 [Min(0)]public float MeanWind=4;
 public float SnowThreshold=0;
 [Min(1)]public float WeatherIntervalHours=3;
 }
 [System.Serializable]public struct WeatherState {public float Temperature,WindSpeed,WindDirection,Intensity,CloudCover;public Precipitation Precipitation;public Season Season;public float Hour;}
}