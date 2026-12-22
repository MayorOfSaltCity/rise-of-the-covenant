using UnityEngine;
using System.Collections.Generic;
namespace Covenant.Animation {
 public sealed class VisemePlayer:MonoBehaviour {
 [SerializeField] AudioSource voice;[SerializeField] FacialPose face;[SerializeField] VisemeTrack track;
 readonly Dictionary<string,float> weights=new();
 public void SetTrack(VisemeTrack value){Clear();track=value;}
 void Clear(){if(face!=null)foreach(var key in weights.Keys)face.Set(key,0);weights.Clear();}
 void Update(){Clear();if(face==null||voice==null||!voice.isPlaying||track==null)return;foreach(var cue in track.Cues??System.Array.Empty<VisemeTrack.Cue>()){if(cue==null||string.IsNullOrEmpty(cue.Channel))continue;float w=VisemeTrack.WeightAt(cue,voice.time);if(w<=0)continue;weights.TryGetValue(cue.Channel,out var old);weights[cue.Channel]=Mathf.Max(old,w);}foreach(var pair in weights)face.Set(pair.Key,pair.Value);}
 void OnDisable(){Clear();}
 }
}