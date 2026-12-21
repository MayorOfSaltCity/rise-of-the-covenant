using UnityEngine;
namespace Covenant.Integration {
 public sealed class NpcSimulationBudget:MonoBehaviour {
 [SerializeField] Transform observer;[SerializeField] float near=20,far=60;[SerializeField] Behaviour[] distantSuspensions;bool suspended;bool[] prior;
 public float IntervalMultiplier=>observer==null?1:Vector3.Distance(observer.position,transform.position)<near?1:4;
 void Update(){if(observer==null)return;bool distant=Vector3.Distance(observer.position,transform.position)>far;if(distant==suspended)return;suspended=distant;if(distant){prior=new bool[distantSuspensions.Length];for(int i=0;i<prior.Length;i++)if(distantSuspensions[i]!=null&&distantSuspensions[i]!=this){prior[i]=distantSuspensions[i].enabled;distantSuspensions[i].enabled=false;}}else Restore();}
 void Restore(){if(prior==null)return;for(int i=0;i<prior.Length;i++)if(distantSuspensions[i]!=null&&distantSuspensions[i]!=this)distantSuspensions[i].enabled=prior[i];prior=null;}
 void OnDisable(){Restore();suspended=false;}
 }
}