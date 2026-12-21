using UnityEngine;
using System.Runtime.InteropServices;
namespace Covenant.Performance {
 public sealed class IosThermalMonitor:MonoBehaviour {
 [SerializeField] MobilePerformance performance;float next;
#if UNITY_IOS && !UNITY_EDITOR
 [DllImport("__Internal")]static extern int CovenantThermalState();
#endif
 void Update(){
#if UNITY_IOS && !UNITY_EDITOR
 if(performance==null||Time.unscaledTime<next)return;next=Time.unscaledTime+5;performance.SetThermalPressure(CovenantThermalState()>=2);
#endif
 }
 }
}