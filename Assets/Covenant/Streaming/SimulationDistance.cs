using UnityEngine;
namespace Covenant.Streaming {
 public sealed class SimulationDistance:MonoBehaviour {
 [SerializeField] Transform observer;[SerializeField,Min(1)]float fullDistance=30,reducedDistance=100;[SerializeField,Min(.1f)]float interval=.5f;
 [SerializeField] MonoBehaviour[] receivers;float next;bool initialized;
 public SimulationLevel Level{get;private set;}
 public static SimulationLevel Classify(float distance,float full,float reduced)=>distance<=full?SimulationLevel.Full:distance<=Mathf.Max(full,reduced)?SimulationLevel.Reduced:SimulationLevel.Abstract;
 void Update(){if(observer==null||Time.unscaledTime<next)return;next=Time.unscaledTime+interval;var level=Classify(Vector3.Distance(observer.position,transform.position),fullDistance,reducedDistance);if(initialized&&level==Level)return;initialized=true;Level=level;foreach(var r in receivers??System.Array.Empty<MonoBehaviour>())if(r is IRegionalSimulation simulation)simulation.SetSimulationLevel(level);}
 }
}