using UnityEngine;
using Covenant.Integration;
namespace Covenant.Spawning {
 public sealed class SpawnNpcIdentity:MonoBehaviour,ISpawnInitialiser {
 [SerializeField] NpcIdentity identity;
 public void Initialise(string instanceId,SpawnDefinition definition,int quantity){if(identity!=null)identity.ConfigureIdentity(instanceId);}
 }
}