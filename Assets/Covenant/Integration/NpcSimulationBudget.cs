using UnityEngine;
namespace Covenant.Integration {
 public sealed class NpcSimulationBudget:MonoBehaviour,Covenant.Streaming.IRegionalSimulation {
 [SerializeField] Transform observer;[SerializeField] float near=20,far=60;[SerializeField] Behaviour[] distantSuspensions;bool suspended;bool[] prior;
 Covenant.Streaming.SimulationLevel? external;
 public void SetSimulationLevel(Covenant.Streaming.SimulationLevel level){external=level;Apply(level==Covenant.Streaming.SimulationLevel.Abstract);}
 public static float GlobalPerformanceMultiplier=1;float performanceMultiplier=1;public void SetPerformanceMultiplier(float value){performanceMultiplier=Mathf.Max(1,value);}
 public float IntervalMultiplier=>GlobalPerformanceMultiplier*performanceMultiplier*(external.HasValue?(external.Value==Covenant.Streaming.SimulationLevel.Full?1:4):observer==null?1:Vector3.Distance(observer.position,transform.position)<near?1:4);
 void Update(){if(external.HasValue||observer==null)return;Apply(Vector3.Distance(observer.position,transform.position)>far);}
 void Apply(bool distant){if(distant==suspended)return;suspended=distant;if(distant){if(distantSuspensions==null)distantSuspensions=System.Array.Empty<Behaviour>();prior=new bool[distantSuspensions.Length];for(int i=0;i<prior.Length;i++)if(distantSuspensions[i]!=null&&distantSuspensions[i]!=this){prior[i]=distantSuspensions[i].enabled;distantSuspensions[i].enabled=false;}}else Restore();}
 void Restore(){if(prior==null)return;for(int i=0;i<prior.Length;i++)if(distantSuspensions[i]!=null&&distantSuspensions[i]!=this)distantSuspensions[i].enabled=prior[i];prior=null;}
 void OnDisable(){Restore();suspended=false;}
 }
}