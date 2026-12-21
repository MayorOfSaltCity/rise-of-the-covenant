using UnityEngine;
using Covenant.Persistence;
using Covenant.WorldMemory;
namespace Covenant.Integration {
 public sealed class WorldMindSave:MonoBehaviour,ISaveParticipant {
 [SerializeField] WorldSaveService service;[SerializeField] NpcWorldHost host;
 public string SaveKey=>"world:mind";
 void OnEnable(){service?.Register(this);}void OnDisable(){service?.Unregister(this);}
 public string Capture()=>host.World.Save();
 public void Validate(string payload){WorldMind.Load(payload);}
 public void Restore(string payload){host.RestoreWorld(WorldMind.Load(payload));}
 }
}