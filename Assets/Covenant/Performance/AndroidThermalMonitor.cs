using UnityEngine;
namespace Covenant.Performance {
 public sealed class AndroidThermalMonitor:MonoBehaviour {
 [SerializeField] MobilePerformance performance;float next;
 void Update(){
#if UNITY_ANDROID && !UNITY_EDITOR
 if(performance==null||Time.unscaledTime<next)return;next=Time.unscaledTime+5;
 try{using var version=new AndroidJavaClass("android.os.Build$VERSION");if(version.GetStatic<int>("SDK_INT")<29)return;using var player=new AndroidJavaClass("com.unity3d.player.UnityPlayer");using var activity=player.GetStatic<AndroidJavaObject>("currentActivity");using var power=activity.Call<AndroidJavaObject>("getSystemService","power");performance.SetThermalPressure(power.Call<int>("getCurrentThermalStatus")>=3);}catch(AndroidJavaException){enabled=false;}
#endif
 }
 }
}