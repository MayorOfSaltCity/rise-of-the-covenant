using UnityEngine;
using Covenant.Streaming;
using Covenant.Climate;
using Covenant.Combat;
namespace Covenant.Audio {
 public sealed class WorldAudioBinding:MonoBehaviour {
 [System.Serializable]public sealed class Region {public string Id;public MusicProfile Music;public AudioClip Ambience;}
 [SerializeField] RegionStreamer streamer;[SerializeField] ClimateDirector climate;[SerializeField] CombatTargeting targeting;[SerializeField] MusicDirector music;[SerializeField] AmbienceDirector ambience;[SerializeField] Region[] regions;[SerializeField] AudioSource rain,snow,wind;
 bool combat;
 void OnEnable(){if(streamer!=null){streamer.CurrentRegionChanged+=RegionChanged;RegionChanged(streamer.CurrentRegion);}if(climate!=null)climate.Updated+=Weather;}
 void OnDisable(){if(streamer!=null)streamer.CurrentRegionChanged-=RegionChanged;if(climate!=null)climate.Updated-=Weather;}
 void RegionChanged(string id){foreach(var r in regions??System.Array.Empty<Region>())if(r!=null&&r.Id==id){music?.SetRegion(r.Music);ambience?.SetAmbience(r.Ambience,1);break;}}
 void Update(){bool active=targeting!=null&&targeting.Target!=null&&targeting.Target.Active;if(active!=combat){combat=active;music?.SetCombat(active);}}
 void Weather(WeatherState w){if(rain!=null)rain.volume=w.Precipitation==Precipitation.Rain?w.Intensity:0;if(snow!=null)snow.volume=w.Precipitation==Precipitation.Snow?w.Intensity:0;if(wind!=null)wind.volume=Mathf.Clamp01(w.WindSpeed/20);}
 }
}