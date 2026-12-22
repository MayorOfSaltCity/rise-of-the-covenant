using System;
using UnityEngine;
using UnityEngine.Playables;
namespace Covenant.Cinematics {
 [Serializable] public sealed class ActorBinding {public string TrackName;public UnityEngine.Object Target;}
 [RequireComponent(typeof(PlayableDirector))]
 public sealed class CinematicBindings:MonoBehaviour {
 [SerializeField] ActorBinding[] bindings;
 public void Apply(PlayableAsset asset){var director=GetComponent<PlayableDirector>();foreach(var output in asset.outputs)foreach(var binding in bindings??Array.Empty<ActorBinding>())if(binding!=null&&binding.TrackName==output.streamName&&binding.Target!=null)director.SetGenericBinding(output.sourceObject,binding.Target);}
 }
}