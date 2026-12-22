using UnityEngine;
using Covenant.Navigation;
namespace Covenant.Factions {
 public sealed class FactionMapOverlay:MonoBehaviour {
 [SerializeField] WorldMap map;[SerializeField] FactionDirector factions;[SerializeField] bool visible;
 public void Toggle()=>visible=!visible;
 void OnGUI(){if(!visible||map==null||factions==null)return;var rect=new Rect(Screen.width*.1f,Screen.height*.1f,Screen.width*.8f,Screen.height*.8f);GUI.Box(rect,"Territorial control");GUI.BeginGroup(rect);foreach(var p in map.Locations){if(p==null||!map.Known(p.Id))continue;var owner=factions.Owner(p.Region);GUI.Label(new Rect(10+p.Position.x*(rect.width-160),30+(1-p.Position.y)*(rect.height-80),150,40),p.Name+"\n"+(owner??"Unclaimed"));}GUI.EndGroup();}
 }
}