using UnityEngine;
using Covenant.Climate;
namespace Covenant.Streaming {
 public sealed class StreamingClimateBinding:MonoBehaviour {
 [SerializeField] RegionStreamer streamer;[SerializeField] ClimateDirector climate;
 void OnEnable(){if(streamer!=null){streamer.CurrentRegionChanged+=Change;Change(streamer.CurrentRegion);}}
 void OnDisable(){if(streamer!=null)streamer.CurrentRegionChanged-=Change;}
 void Change(string id){if(climate!=null&&!string.IsNullOrEmpty(id))climate.SetRegion(id);}
 }
}