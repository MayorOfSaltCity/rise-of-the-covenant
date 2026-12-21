using UnityEngine;
namespace Covenant.Performance {
 public sealed class RuntimeTelemetry:MonoBehaviour {
 [SerializeField] MobilePerformance performance;
 public float AverageFrameMs{get;private set;} public float WorstFrameMs{get;private set;} public long PeakAllocatedBytes{get;private set;}
 int count;
 void Update(){float ms=Time.unscaledDeltaTime*1000;count++;AverageFrameMs+=(ms-AverageFrameMs)/count;WorstFrameMs=Mathf.Max(WorstFrameMs,ms);if(performance!=null)PeakAllocatedBytes=System.Math.Max(PeakAllocatedBytes,performance.AllocatedBytes);}
 public void ResetSample(){count=0;AverageFrameMs=WorstFrameMs=0;PeakAllocatedBytes=0;}
 }
}