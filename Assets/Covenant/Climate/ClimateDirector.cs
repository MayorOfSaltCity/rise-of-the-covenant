using System;
using UnityEngine;
using Covenant.Quests;
using Covenant.Persistence;
namespace Covenant.Climate {
 [Serializable]public sealed class ClimateSnapshot {public string Region;public int Seed;public bool Override;public bool Indefinite;public double Until;public WeatherState Forced;}
 public sealed class ClimateDirector:MonoBehaviour,ISaveParticipant {
 [SerializeField] ClimateProfile[] profiles;[SerializeField] string initialRegion;[SerializeField] int seed=42;[SerializeField,Min(1)]int daysPerSeason=90;
 [SerializeField] MonoBehaviour clockSource;[SerializeField] WorldSaveService service;
 [SerializeField,Min(.1f)]float transitionSeconds=5;bool initialized;
 ClimateSnapshot state;ClimateProfile ownedFallback;public WeatherState Current{get;private set;}public event Action<WeatherState> Updated;
 public string SaveKey=>"world:climate";
 ClimateProfile Find(string id)=>Array.Find(profiles??Array.Empty<ClimateProfile>(),p=>p!=null&&p.Id==id);
 void Awake(){state=new ClimateSnapshot{Region=initialRegion,Seed=seed};}
 // Existing authored bindings take precedence. Older assembled scenes may have no climate profile or clock.
 public void EnsureRuntimeBinding(MonoBehaviour clock){
  if(!(clockSource is IQuestClock)&&clock is IQuestClock)clockSource=clock;
  if(!string.IsNullOrEmpty(state.Region)&&Find(state.Region)!=null)return;
  var first=Array.Find(profiles??Array.Empty<ClimateProfile>(),p=>p!=null&&!string.IsNullOrEmpty(p.Id));
  if(first==null){
   ownedFallback=ScriptableObject.CreateInstance<ClimateProfile>();ownedFallback.name="Covenant default climate (runtime)";ownedFallback.Id="world-default";
   ownedFallback.hideFlags=HideFlags.DontSave;profiles=new[]{ownedFallback};first=ownedFallback;
  }
  state.Region=first.Id;initialized=false;
 }
 void OnDestroy(){if(ownedFallback!=null)Destroy(ownedFallback);}
 void OnEnable(){if(service==null)service=WorldSaveService.Instance;service?.Register(this);}
 void OnDisable(){service?.Unregister(this);}
 public bool SetRegion(string id){if(Find(id)==null)return false;state.Region=id;return true;}
 public bool Force(WeatherState weather,double duration){if(!(clockSource is IQuestClock clock)||duration<=0||double.IsNaN(duration)||double.IsInfinity(duration)||!Valid(weather))return false;SetOverride(weather,clock.WorldSeconds+duration,false);return true;}
 // A manual override uses the same saved weather state as timed overrides, but has no expiry.
 public bool Force(WeatherState weather){
  if(!(clockSource is IQuestClock clock)||Find(state.Region)==null)return false;
  double now=clock.WorldSeconds;
  if(now<0||double.IsNaN(now)||double.IsInfinity(now)||!Valid(weather))return false;
  SetOverride(weather,0,true);
  RefreshWeather(true);
  return true;
 }
 void SetOverride(WeatherState weather,double until,bool indefinite){state.Override=true;state.Until=until;state.Indefinite=indefinite;state.Forced=weather;}
 public bool TryGetOverride(out WeatherState weather){weather=state.Forced;return state.Override;}
 public void ClearOverride(){state.Override=false;state.Indefinite=false;}
 public void ClearOverride(bool immediate){ClearOverride();if(immediate)RefreshWeather(true);}
 static bool Finite(float f)=>!float.IsNaN(f)&&!float.IsInfinity(f);
 static bool Valid(WeatherState w)=>Finite(w.Temperature)&&Finite(w.WindSpeed)&&w.WindSpeed>=0&&Finite(w.WindDirection)&&Finite(w.Intensity)&&w.Intensity>=0&&w.Intensity<=1&&Finite(w.CloudCover)&&w.CloudCover>=0&&w.CloudCover<=1&&Enum.IsDefined(typeof(Precipitation),w.Precipitation);
 void Update(){RefreshWeather(false);}
 void RefreshWeather(bool immediate){if(!(clockSource is IQuestClock clock)||Find(state.Region)==null)return;double now=clock.WorldSeconds;if(now<0||double.IsNaN(now)||double.IsInfinity(now))return;var natural=ClimateSimulation.Evaluate(Find(state.Region),now,state.Seed,daysPerSeason);if(state.Override&&!state.Indefinite&&now>=state.Until)state.Override=false;var next=state.Override?state.Forced:natural;next.Hour=natural.Hour;next.Season=natural.Season;if(initialized&&!immediate){float t=1-Mathf.Exp(-Time.deltaTime/Mathf.Max(.1f,transitionSeconds));next.Temperature=Mathf.Lerp(Current.Temperature,next.Temperature,t);next.WindSpeed=Mathf.Lerp(Current.WindSpeed,next.WindSpeed,t);next.WindDirection=Mathf.LerpAngle(Current.WindDirection,next.WindDirection,t);next.CloudCover=Mathf.Lerp(Current.CloudCover,next.CloudCover,t);next.Intensity=Mathf.Lerp(Current.Intensity,next.Intensity,t);}initialized=true;Current=next;Updated?.Invoke(next);}
 public string Capture()=>JsonUtility.ToJson(state);
 public void Validate(string payload){var s=JsonUtility.FromJson<ClimateSnapshot>(payload);if(s==null||Find(s.Region)==null||double.IsNaN(s.Until)||double.IsInfinity(s.Until)||s.Until<0||s.Override&&!Valid(s.Forced))throw new ArgumentException("Invalid climate snapshot");}
 public void Restore(string payload){Validate(payload);state=JsonUtility.FromJson<ClimateSnapshot>(payload);initialized=false;}
 }
}