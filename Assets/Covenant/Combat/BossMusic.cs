using UnityEngine;
namespace Covenant.Combat {
 [RequireComponent(typeof(AudioSource))]
 public sealed class BossMusic:MonoBehaviour {
 AudioSource source;float loopStart,loopEnd;bool active;bool paused;int previousSample;public int Cycle{get;private set;}
 public float Position=>source==null||source.clip==null?0:(float)source.timeSamples/source.clip.frequency;
 public bool Playing=>source!=null&&source.isPlaying;
 void Awake(){source=GetComponent<AudioSource>();source.playOnAwake=false;}
 public bool StartTrack(AudioClip clip,float start=0,float end=0){if(clip==null)return false;if(end>0&&(start<0||end<=start||end>clip.length))return false;source.Stop();source.clip=clip;loopStart=start;loopEnd=end;active=true;source.loop=true;source.timeSamples=0;previousSample=0;Cycle=0;paused=false;source.Play();return true;}
 void Update(){if(!active||source.clip==null)return;bool pause=Time.timeScale==0;if(pause!=paused){paused=pause;if(paused)source.Pause();else source.UnPause();}if(source.isPlaying){int sample=source.timeSamples;if(loopEnd>0&&Position>=loopEnd){source.timeSamples=Mathf.Clamp(Mathf.RoundToInt(loopStart*source.clip.frequency),0,source.clip.samples-1);sample=source.timeSamples;Cycle++;}else if(sample<previousSample)Cycle++;previousSample=sample;}}
 public void RestorePosition(float seconds,int cycle){if(source==null||source.clip==null)return;source.timeSamples=Mathf.Clamp(Mathf.RoundToInt(seconds*source.clip.frequency),0,source.clip.samples-1);previousSample=source.timeSamples;Cycle=Mathf.Max(0,cycle);}
 public void StopTrack(){active=false;source.Stop();paused=false;}
 }
}