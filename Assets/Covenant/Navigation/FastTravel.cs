using UnityEngine;
namespace Covenant.Navigation {
 public interface ITravelPolicy {bool CanTravel(string from,string to);}
 public sealed class FastTravel:MonoBehaviour {
 [SerializeField] WorldMap map;[SerializeField] Transform player;[SerializeField] MonoBehaviour policy;
 [System.Serializable] public sealed class Destination {public string Id;public Transform Anchor;}
 [SerializeField] Destination[] destinations;
 public bool TryTravel(string id){if(map==null||player==null||!(policy is ITravelPolicy rules)||!rules.CanTravel(map.Current,id)||map.Find(map.Current)?.FastTravel!=true||map.Find(id)?.FastTravel!=true||map.Route(map.Current,id).Length==0)return false;var destination=System.Array.Find(destinations??System.Array.Empty<Destination>(),d=>d!=null&&d.Id==id&&d.Anchor!=null);if(destination==null)return false;var controller=player.GetComponent<CharacterController>();bool enabled=controller!=null&&controller.enabled;if(enabled)controller.enabled=false;player.SetPositionAndRotation(destination.Anchor.position,destination.Anchor.rotation);if(enabled)controller.enabled=true;return map.Arrive(id);}
 }
}