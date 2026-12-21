using System.Collections.Generic;
using UnityEngine;
namespace Covenant.Combat {
 public sealed class CombatEffectPool:MonoBehaviour {
 [SerializeField] GameObject prefab;
 [SerializeField,Min(1)] int capacity=16;
 [SerializeField,Min(.01f)] float lifetime=1;
 readonly List<GameObject> instances=new List<GameObject>();
 readonly List<float> expiry=new List<float>();
 public bool Play(Vector3 position,Quaternion rotation){
 if(prefab==null)return false;int index=-1;for(int i=0;i<instances.Count;i++)if(!instances[i].activeSelf){index=i;break;}
 if(index<0){if(instances.Count>=capacity)return false;index=instances.Count;instances.Add(Instantiate(prefab,transform));expiry.Add(0);}
 var instance=instances[index];instance.transform.SetPositionAndRotation(position,rotation);instance.SetActive(true);expiry[index]=Time.time+lifetime;return true;
 }
 void Update(){for(int i=0;i<instances.Count;i++)if(instances[i].activeSelf&&Time.time>=expiry[i])instances[i].SetActive(false);}
 }
}