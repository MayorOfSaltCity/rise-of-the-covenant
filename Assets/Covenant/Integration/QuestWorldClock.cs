using UnityEngine;
using Covenant.Quests;
using Covenant.Persistence;
namespace Covenant.Integration {
 public sealed class QuestWorldClock:MonoBehaviour,IWorldClock,IAdvanceableQuestClock,IOptionalSaveParticipant {
 [SerializeField] WorldSaveService service;[SerializeField,Min(0)]float rate=60;
 double seconds; bool suspended, skipFrame,registered;
 void OnApplicationPause(bool paused){suspended=paused;skipFrame=true;}
 void OnApplicationFocus(bool focused){skipFrame=true;}

 public static System.DateTimeOffset SimulationTimestamp { get { var clock=FindFirstObjectByType<QuestWorldClock>(); return System.DateTimeOffset.UnixEpoch.AddSeconds(clock==null?0:clock.WorldSeconds); } }
 public double WorldSeconds=>seconds;public float Hour=>(float)(seconds/3600%24);
 public string SaveKey=>"world:clock";
 public string DefaultPayload=>"32400";
 public void EnsureRegistered(){if(registered||!isActiveAndEnabled)return;if(service==null)service=WorldSaveService.Instance;if(service!=null){service.Register(this);registered=true;}}
 void OnEnable(){EnsureRegistered();}
 void OnDisable(){if(registered)service?.Unregister(this);registered=false;}
 public void AdvanceWorld(double amount){if(amount<0||double.IsNaN(amount)||double.IsInfinity(amount))throw new System.ArgumentException();seconds+=amount;}void Update(){if(suspended||!Application.isFocused||Time.timeScale==0)return;var life=Covenant.Core.GameLifecycle.Instance;if(life!=null&&!life.Modes.AcceptsMovement&&life.Modes.Current!=Covenant.Core.GameMode.Cinematic)return;if(skipFrame){skipFrame=false;return;}AdvanceWorld(Time.deltaTime*rate);}
 public string Capture()=>seconds.ToString("R",System.Globalization.CultureInfo.InvariantCulture);
 public void Validate(string payload){if(!double.TryParse(payload,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out var value)||value<0||double.IsNaN(value)||double.IsInfinity(value))throw new System.ArgumentException("Invalid world clock");}
 public void Restore(string payload){Validate(payload);seconds=double.Parse(payload,System.Globalization.CultureInfo.InvariantCulture);}
 }
}