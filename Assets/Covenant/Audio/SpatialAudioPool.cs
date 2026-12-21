using UnityEngine;
namespace Covenant.Audio {
 public sealed class SpatialAudioPool:MonoBehaviour {
 [SerializeField,Min(1)]int voices=16;[SerializeField] UnityEngine.Audio.AudioMixerGroup output;AudioSource[] sources;
 void Awake(){sources=new AudioSource[Mathf.Max(1,voices)];for(int i=0;i<sources.Length;i++){var g=new GameObject("Spatial voice "+i);g.transform.SetParent(transform);var s=g.AddComponent<AudioSource>();s.playOnAwake=false;s.spatialBlend=1;s.outputAudioMixerGroup=output;sources[i]=s;}}
 public bool Play(AudioClip clip,Vector3 position,float volume=1,float pitch=1,float distance=30){if(clip==null||sources==null)return false;foreach(var s in sources){if(s.isPlaying)continue;s.transform.position=position;s.clip=clip;s.volume=Mathf.Clamp01(volume);s.pitch=Mathf.Clamp(pitch,.1f,3);s.maxDistance=Mathf.Max(1,distance);s.Play();return true;}return false;}
 }
}