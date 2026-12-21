using UnityEngine;
using Covenant.Performance;
using Covenant.Streaming;
using Covenant.Audio;
namespace Covenant.Integration {
 public sealed class PerformanceBinding:MonoBehaviour {
 [SerializeField] MobilePerformance performance;[SerializeField] RegionStreamer streamer;[SerializeField] SpatialAudioPool audioPool;
 [SerializeField] NpcSimulationBudget[] npcs;
 void OnEnable(){if(performance==null)return;performance.Changed+=Apply;Apply(performance.Tier);}
 void OnDisable(){if(performance!=null)performance.Changed-=Apply;NpcSimulationBudget.GlobalPerformanceMultiplier=1;}
 void Apply(PerformanceTier tier){bool low=tier==PerformanceTier.Low;bool high=tier==PerformanceTier.High;streamer?.SetRegionBudget(low?1:high?4:2);audioPool?.SetVoiceBudget(low?6:high?16:10);NpcSimulationBudget.GlobalPerformanceMultiplier=low?2:high?1:1.5f;}
 }
}