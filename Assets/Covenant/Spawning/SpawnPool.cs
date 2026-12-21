using System.Collections.Generic;
using UnityEngine;
namespace Covenant.Spawning {
 public interface IPooledSpawn {void ResetForReuse();}
 public sealed class SpawnPool:MonoBehaviour {
 [SerializeField,Min(0)]int limitPerPrefab=8;
 readonly Dictionary<GameObject,Stack<GameObject>> pools=new Dictionary<GameObject,Stack<GameObject>>();
 public GameObject Rent(GameObject prefab,Vector3 position,Quaternion rotation){if(!pools.TryGetValue(prefab,out var stack))pools.Add(prefab,stack=new Stack<GameObject>());GameObject obj=null;while(stack.Count>0&&obj==null)obj=stack.Pop();if(obj==null)obj=Instantiate(prefab,position,rotation);else{obj.transform.SetPositionAndRotation(position,rotation);foreach(var c in obj.GetComponentsInChildren<MonoBehaviour>(true))if(c is IPooledSpawn reset)reset.ResetForReuse();}return obj;}
 public void Return(GameObject prefab,GameObject obj){if(obj==null)return;obj.SetActive(false);if(!pools.TryGetValue(prefab,out var stack))pools.Add(prefab,stack=new Stack<GameObject>());if(stack.Count>=limitPerPrefab)Destroy(obj);else stack.Push(obj);}
 }
}