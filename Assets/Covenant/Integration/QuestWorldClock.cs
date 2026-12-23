using UnityEngine;
using Covenant.Quests;
using Covenant.Persistence;
namespace Covenant.Integration {
 public sealed class QuestWorldClock:MonoBehaviour,IWorldClock,IAdvanceableQuestClock,ISaveParticipant {
 [SerializeField] WorldSaveService service;[SerializeField,Min(0)]float rate=60;
 double seconds; bool suspended, skipFrame;
 void OnApplicationPause(bool paused){suspended=paused;skipFrame=true;}
 void OnApplicationFocus(bool focused){skipFrame=true;}

 public double WorldSeconds=>seconds;public float Hour=>(float)(seconds/3600%24);
 public string SaveKey=>"world:clock";
 void OnEnable(){if(service==null)service=WorldSaveService.Instance;service?.Register(this);}
 void OnDisable(){service?.Unregister(this);}
 public void AdvanceWorld(double amount){if(amount<0||double.IsNaN(amount)||double.IsInfinity(amount))throw new System.ArgumentException();seconds+=amount;}void Update(){if(suspended||!Application.isFocused||Time.timeScale==0)return;if(skipFrame){skipFrame=false;return;}AdvanceWorld(Time.deltaTime*rate);}
 public string Capture()=>seconds.ToString("R",System.Globalization.CultureInfo.InvariantCulture);
 public void Validate(string payload){if(!double.TryParse(payload,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out var value)||value<0||double.IsNaN(value)||double.IsInfinity(value))throw new System.ArgumentException("Invalid world clock");}
 public void Restore(string payload){Validate(payload);seconds=double.Parse(payload,System.Globalization.CultureInfo.InvariantCulture);}
 }
}