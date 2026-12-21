using UnityEngine;
namespace Covenant.Audio {
 public sealed class AmbienceDirector:MonoBehaviour {
 [SerializeField] AudioSource source;
 public void SetAmbience(AudioClip clip,float volume){if(source==null)return;source.volume=Mathf.Clamp01(volume);if(source.clip==clip&&source.isPlaying)return;source.Stop();source.clip=clip;source.loop=true;if(clip!=null)source.Play();}
 }
}