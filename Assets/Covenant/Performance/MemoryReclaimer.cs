using UnityEngine;
using System.Collections;
namespace Covenant.Performance {
 public sealed class MemoryReclaimer:MonoBehaviour {
 [SerializeField] MobilePerformance performance;[SerializeField,Min(10)]float cooldown=60;
 bool pending,busy;float next;
 void OnEnable(){Application.lowMemory+=Request;}
 void OnDisable(){Application.lowMemory-=Request;}
 public void Request(){pending=true;}
 void Update(){if(!pending||busy||Time.unscaledTime<next)return;StartCoroutine(Reclaim());}
 IEnumerator Reclaim(){pending=false;busy=true;try{yield return Resources.UnloadUnusedAssets();next=Time.unscaledTime+cooldown;}finally{busy=false;}}
 }
}