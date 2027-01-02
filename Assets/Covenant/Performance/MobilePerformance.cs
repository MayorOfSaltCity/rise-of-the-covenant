using System;
using UnityEngine;
using UnityEngine.Profiling;
namespace Covenant.Performance {
 public sealed class MobilePerformance:MonoBehaviour {
 public static MobilePerformance Active{get;private set;}
 public static PerformanceTier RenderTier{get{var cap=PerformancePolicy.QualityTier(QualitySettings.names[QualitySettings.GetQualityLevel()]);return Active==null?cap:(PerformanceTier)Mathf.Min((int)cap,(int)Active.Tier);}}
 [SerializeField] PerformanceTier initial=PerformanceTier.Balanced;
 [SerializeField,Min(64)]int memoryBudgetMB=512;
 [SerializeField,Min(1)]float sampleSeconds=10;
 public PerformanceTier Tier{get;private set;}
 public event Action<PerformanceTier> Changed;
 public long AllocatedBytes=>Profiler.GetTotalAllocatedMemoryLong();
 float elapsed,total,pressureUntil;int frames;bool thermal;
 public void SetThermalPressure(bool value){thermal=value;if(value)Apply(PerformanceTier.Low);}
 void OnEnable(){Active=this;elapsed=total=0;frames=0;Application.lowMemory+=LowMemory;Apply(initial);}
 void OnDisable(){Application.lowMemory-=LowMemory;if(Active==this)Active=null;}
 void LowMemory(){pressureUntil=Time.unscaledTime+60;Apply(PerformanceTier.Low);}
 void OnApplicationPause(bool paused){elapsed=total=0;frames=0;if(paused)Application.targetFrameRate=15;else Apply(Tier);}
 void Update(){float dt=Time.unscaledDeltaTime;if(dt<=0)return;elapsed+=dt;total+=dt;frames++;if(elapsed<sampleSeconds)return;
 bool charging=SystemInfo.batteryStatus==BatteryStatus.Charging||SystemInfo.batteryStatus==BatteryStatus.Full;
 var next=PerformancePolicy.Evaluate(Tier,1000*total/Mathf.Max(1,frames),SystemInfo.batteryLevel,charging,Time.unscaledTime<pressureUntil||(Application.isMobilePlatform&&AllocatedBytes>(long)memoryBudgetMB*1024*1024),thermal);
 elapsed=total=0;frames=0;if(next!=Tier)Apply(next);}
 void Apply(PerformanceTier tier){Tier=tier;QualitySettings.vSyncCount=0;Application.targetFrameRate=PerformancePolicy.FrameRate(tier);QualitySettings.shadowDistance=tier==PerformanceTier.Low?20:tier==PerformanceTier.Balanced?40:70;QualitySettings.lodBias=tier==PerformanceTier.Low?.65f:tier==PerformanceTier.Balanced?1:1.5f;Changed?.Invoke(tier);}
 }
}
