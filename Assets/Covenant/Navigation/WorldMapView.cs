using UnityEngine;
namespace Covenant.Navigation {
 public sealed class WorldMapView:MonoBehaviour {
 [SerializeField] WorldMap map;[SerializeField] Texture2D artwork;[SerializeField] bool visible;
 public void Toggle()=>visible=!visible;
 void OnGUI(){if(!visible||map==null)return;var area=new Rect(Screen.width*.08f,Screen.height*.08f,Screen.width*.84f,Screen.height*.84f);GUI.Box(area,"World map");var plot=new Rect(area.x+16,area.y+40,area.width-32,area.height-100);if(artwork!=null)GUI.DrawTexture(plot,artwork,ScaleMode.StretchToFill);foreach(var p in map.Locations){if(p==null||!map.Known(p.Id))continue;var x=plot.x+Mathf.Clamp01(p.Position.x)*plot.width;var y=plot.y+(1-Mathf.Clamp01(p.Position.y))*plot.height;if(GUI.Button(new Rect(x-48,y-16,96,32),(p.Id==map.Current?"● ":p.Id==map.Waypoint?"◆ ":"")+p.Name))map.SetWaypoint(p.Id);}var route=map.Route(map.Current,map.Waypoint);GUI.Label(new Rect(area.x+16,area.yMax-52,area.width-140,40),route.Length==0?"Select a destination":string.Join(" → ",route));if(GUI.Button(new Rect(area.xMax-100,area.yMax-48,84,36),"Close"))visible=false;}
 }
}