using UnityEngine;
using System.Collections.Generic;
namespace Covenant.Animation {
 public sealed class EquipmentSockets:MonoBehaviour {
 [System.Serializable]public sealed class Socket {public string Id;public Transform Anchor;}
 [SerializeField] Socket[] sockets;readonly Dictionary<string,GameObject> equipped=new();
 public bool Attach(string id,GameObject prefab){if(prefab==null||string.IsNullOrEmpty(id))return false;var socket=System.Array.Find(sockets??System.Array.Empty<Socket>(),s=>s!=null&&s.Id==id&&s.Anchor!=null);if(socket==null)return false;var instance=Instantiate(prefab,socket.Anchor,false);Remove(id);equipped[id]=instance;return true;}
 public void Remove(string id){if(equipped.TryGetValue(id,out var old)){equipped.Remove(id);if(old!=null)Destroy(old);}}
 void OnDestroy(){foreach(var obj in equipped.Values)if(obj!=null)Destroy(obj);equipped.Clear();}
 }
}