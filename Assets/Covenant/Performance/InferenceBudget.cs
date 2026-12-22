using UnityEngine;
namespace Covenant.Performance {
 public sealed class InferenceBudget:MonoBehaviour {
 [SerializeField] MobilePerformance performance;
 int active;float next;
 public int MaxTokens=>PerformancePolicy.InferenceTokens(performance==null?PerformanceTier.Balanced:performance.Tier);
 public bool TryAcquire(){if(active!=0||Time.unscaledTime<next)return false;active=1;return true;}
 public void Release(){if(active==0)return;active=0;next=Time.unscaledTime+(performance!=null&&performance.Tier==PerformanceTier.Low?2:.25f);}
 }
}