using UnityEngine;
using Covenant.Navigation;
namespace Covenant.Climate {
 public sealed class ClimateRegionBinding:MonoBehaviour {
 [SerializeField] WorldMap map;[SerializeField] ClimateDirector climate;
 void OnEnable(){if(map!=null)map.Changed+=Refresh;Refresh();}
 void OnDisable(){if(map!=null)map.Changed-=Refresh;}
 void Refresh(){var region=map?.Find(map.Current)?.Region;if(!string.IsNullOrEmpty(region))climate?.SetRegion(region);}
 }
}