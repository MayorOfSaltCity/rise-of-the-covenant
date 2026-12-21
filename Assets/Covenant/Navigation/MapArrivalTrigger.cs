using UnityEngine;
namespace Covenant.Navigation {
 public sealed class MapArrivalTrigger:MonoBehaviour {
 [SerializeField] WorldMap map;[SerializeField] Transform player;[SerializeField] string locationId;
 void OnTriggerEnter(Collider other){if(map!=null&&player!=null&&(other.transform==player||other.transform.IsChildOf(player)))map.Arrive(locationId);}
 }
}