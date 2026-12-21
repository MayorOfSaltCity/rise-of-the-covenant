using UnityEngine;
namespace Covenant.Animation {
 [CreateAssetMenu(menuName="Covenant/Animation/Viseme Track")]
 public sealed class VisemeTrack:ScriptableObject {
 [System.Serializable]public sealed class Cue {public float Start,End;public string Channel;[Range(0,1)]public float Weight=1;}
 public Cue[] Cues;
 public static float WeightAt(Cue cue,float time)=>cue!=null&&time>=cue.Start&&time<cue.End?Mathf.Clamp01(cue.Weight):0;
 }
}