using UnityEngine;
namespace Covenant.Combat {
 [RequireComponent(typeof(AudioSource))]
 public sealed class BossMusic:MonoBehaviour {
 AudioSource source;bool paused;int previousSample;public int Cycle{get;private set;}
 public float Position=>source==null||source.clip==null?0:(float)source.timeSamples/source.clip.frequency;
 public bool Playing=>source!=null&&source.isPlaying;
 void Awake(){source=GetComponent<AudioSource>();source.playOnAwake=false;}
 public bool StartTrack(AudioClip clip){if(clip==null)return false;source.Stop();source.clip=clip;source.loop=true;source.timeSamples=0;previousSample=0;Cycle=0;paused=false;source.Play();return true;}
 void Update(){if(source.clip==null)return;bool pause=Time.timeScale==0;if(pause!=paused){paused=pause;if(paused)source.Pause();else source.UnPause();}if(source.isPlaying){int sample=source.timeSamples;if(sample<previousSample)Cycle++;previousSample=sample;}}
 public void StopTrack(){source.Stop();paused=false;}
 }
}