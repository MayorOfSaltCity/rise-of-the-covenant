using UnityEngine;
using Covenant.Quests;
using Covenant.Persistence;
namespace Covenant.Integration {
 public sealed class QuestWorldClock:MonoBehaviour,IWorldClock,IAdvanceableQuestClock,ISaveParticipant {
 [SerializeField] WorldSaveService service;[SerializeField,Min(0)]float rate=20;
 double seconds; bool suspended, skipFrame;
 void OnApplicationPause(bool paused){suspended=paused;skipFrame=true;}
 void OnApplicationFocus(bool focused){skipFrame=true;}

 public static System.DateTimeOffset SimulationTimestamp { get { var clock=FindFirstObjectByType<QuestWorldClock>(); return System.DateTimeOffset.UnixEpoch.AddSeconds(clock==null?0:clock.WorldSeconds); } }
 public double WorldSeconds=>seconds;public float Hour=>(float)(seconds/3600%24);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
 public float Multiplier=>rate;
 public const float MaximumDeveloperMultiplier=3600f;
 public bool TrySetMultiplier(float multiplier){
  if(float.IsNaN(multiplier)||float.IsInfinity(multiplier)||multiplier<0||multiplier>MaximumDeveloperMultiplier)return false;
  rate=multiplier;
  return true;
 }
#endif
 public string SaveKey=>"world:clock";
 void OnEnable(){if(service==null)service=WorldSaveService.Instance;service?.Register(this);}
 void OnDisable(){service?.Unregister(this);}
 public void AdvanceWorld(double amount){if(amount<0||double.IsNaN(amount)||double.IsInfinity(amount))throw new System.ArgumentException();seconds+=amount;}void Update(){if(suspended||!Application.isFocused||Time.timeScale==0)return;var life=Covenant.Core.GameLifecycle.Instance;if(life!=null&&!life.Modes.AcceptsMovement&&life.Modes.Current!=Covenant.Core.GameMode.Cinematic)return;if(skipFrame){skipFrame=false;return;}AdvanceWorld(Time.deltaTime*rate);}
 public string Capture()=>seconds.ToString("R",System.Globalization.CultureInfo.InvariantCulture);
 public void Validate(string payload){if(!double.TryParse(payload,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out var value)||value<0||double.IsNaN(value)||double.IsInfinity(value))throw new System.ArgumentException("Invalid world clock");}
 public void Restore(string payload){Validate(payload);seconds=double.Parse(payload,System.Globalization.CultureInfo.InvariantCulture);}
 }
}