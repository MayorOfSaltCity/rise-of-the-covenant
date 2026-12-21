using UnityEngine;
namespace Covenant.Audio {
 public sealed class MusicDirector:MonoBehaviour {
 [SerializeField] AudioSource first,second;[SerializeField] MusicProfile region;
 MusicProfile boss;int phase;bool combat;AudioSource incoming,outgoing;float elapsed,duration,target;bool fading;
 public void SetRegion(MusicProfile profile){region=profile;Refresh();}
 public void SetCombat(bool active){combat=active;Refresh();}
 public void BeginBoss(MusicProfile profile){boss=profile;phase=0;Refresh();}
 public void SetBossPhase(int value){phase=Mathf.Max(0,value);Refresh();}
 public void EndBoss(){boss=null;Refresh();}
 void Start(){Refresh();}
 void Refresh(){var p=boss!=null?boss:region;if(p==null)return;AudioClip clip=boss!=null&&p.BossPhases!=null&&p.BossPhases.Length>0?p.BossPhases[Mathf.Clamp(phase,0,p.BossPhases.Length-1)]:combat?p.Combat:p.Exploration;if(clip==null)clip=p.Exploration;if(first==null||second==null||first==second||clip==null)return;if(incoming!=null&&incoming.clip==clip&&incoming.isPlaying)return;outgoing=incoming;incoming=incoming==first?second:first;incoming.Stop();incoming.clip=clip;incoming.loop=true;incoming.volume=0;incoming.Play();elapsed=0;duration=Mathf.Max(.05f,p.FadeSeconds);target=p.Volume;startVolume=outgoing!=null?outgoing.volume:0;fading=true;}
 float startVolume;
 void Update(){if(!fading)return;elapsed+=Time.unscaledDeltaTime;float t=Mathf.Clamp01(elapsed/duration);incoming.volume=target*t;if(outgoing!=null)outgoing.volume=startVolume*(1-t);if(t>=1){if(outgoing!=null)outgoing.Stop();fading=false;}}
 }
}