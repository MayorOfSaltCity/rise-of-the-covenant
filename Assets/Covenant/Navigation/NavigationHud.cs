using UnityEngine;
namespace Covenant.Navigation {
 public sealed class NavigationHud:MonoBehaviour {
 [SerializeField] WorldMap map;[SerializeField] Transform player;[SerializeField] Texture2D artwork;
 [System.Serializable] public sealed class Anchor {public string Id;public Transform Position;}
 [SerializeField] Anchor[] anchors;
 void OnGUI(){if(map==null||player==null)return;float size=Mathf.Min(Screen.height*.24f,180);var rect=new Rect(Screen.width-size-12,12,size,size);GUI.Box(rect,"");if(artwork!=null)GUI.DrawTexture(rect,artwork);foreach(var p in map.Locations){if(p==null||!map.Known(p.Id))continue;GUI.Label(new Rect(rect.x+p.Position.x*size-8,rect.y+(1-p.Position.y)*size-8,24,24),p.Id==map.Current?"●":p.Id==map.Waypoint?"◆":"·");}var route=map.Route(map.Current,map.Waypoint);string next=route.Length>1?route[1]:map.Waypoint;var a=System.Array.Find(anchors??System.Array.Empty<Anchor>(),x=>x!=null&&x.Id==next);if(a!=null&&a.Position!=null){var direction=a.Position.position-player.position;direction.y=0;float bearing=Vector3.SignedAngle(player.forward,direction,Vector3.up);GUI.Label(new Rect(rect.x,rect.yMax+4,size,48),map.Find(next)?.Name+" "+Mathf.RoundToInt(bearing)+"° / "+Mathf.RoundToInt(direction.magnitude)+" m");}}
 }
}