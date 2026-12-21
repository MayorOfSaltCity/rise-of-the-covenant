using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using System.Collections.Generic;
namespace Covenant.Audio {
 public sealed class MusicDirector:MonoBehaviour {
 [SerializeField] AudioSource first,second;[SerializeField] MusicProfile region;
 MusicProfile boss;int phase,revision;bool combat;AudioSource incoming,outgoing;float elapsed,duration,target,startVolume;bool fading;
 readonly Dictionary<AudioSource,AsyncOperationHandle<AudioClip>> handles=new();
 public void SetRegion(MusicProfile profile){region=profile;Refresh();}
 public void SetCombat(bool active){combat=active;Refresh();}
 public void BeginBoss(MusicProfile profile){boss=profile;phase=0;Refresh();}
 public void SetBossPhase(int value){phase=Mathf.Max(0,value);Refresh();}
 public void EndBoss(){boss=null;Refresh();}
 void Start(){Refresh();}
 void Refresh(){
 int request=++revision;var p=boss!=null?boss:region;if(p==null)return;
 bool isBoss=boss!=null;
 AudioClip fallback=isBoss&&p.BossPhases!=null&&p.BossPhases.Length>0?p.BossPhases[Mathf.Clamp(phase,0,p.BossPhases.Length-1)]:combat?p.Combat:p.Exploration;
 if(fallback==null)fallback=p.Exploration;
 string key=isBoss&&p.BossPhaseKeys!=null&&p.BossPhaseKeys.Length>0?p.BossPhaseKeys[Mathf.Clamp(phase,0,p.BossPhaseKeys.Length-1)]:combat?p.CombatKey:p.ExplorationKey;
 if(string.IsNullOrWhiteSpace(key)){Play(fallback,p,null);return;}
 var h=Addressables.LoadAssetAsync<AudioClip>(key);
 h.Completed+=op=>{
 if(this==null||request!=revision){Addressables.Release(op);return;}
 if(op.Status==AsyncOperationStatus.Succeeded&&op.Result!=null){Play(op.Result,p,op);}
 else{Addressables.Release(op);Play(fallback,p,null);}
 };
 }
 void ReleaseSource(AudioSource source){
 if(source==null)return;source.Stop();source.clip=null;
 if(handles.TryGetValue(source,out var h)){handles.Remove(source);Addressables.Release(h);}
 }
 void Play(AudioClip clip,MusicProfile p,AsyncOperationHandle<AudioClip>? handle){
 if(first==null||second==null||first==second||clip==null||(incoming!=null&&incoming.clip==clip&&incoming.isPlaying)){
 if(handle.HasValue)Addressables.Release(handle.Value);return;}
 outgoing=incoming;incoming=incoming==first?second:first;ReleaseSource(incoming);
 if(handle.HasValue)handles[incoming]=handle.Value;
 incoming.clip=clip;incoming.loop=true;incoming.volume=0;incoming.Play();
 elapsed=0;duration=Mathf.Max(.05f,p.FadeSeconds);target=p.Volume;startVolume=outgoing!=null?outgoing.volume:0;fading=true;
 }
 void Update(){if(!fading)return;elapsed+=Time.unscaledDeltaTime;float t=Mathf.Clamp01(elapsed/duration);incoming.volume=target*t;if(outgoing!=null)outgoing.volume=startVolume*(1-t);if(t>=1){ReleaseSource(outgoing);outgoing=null;fading=false;}}
 void OnDestroy(){revision++;ReleaseSource(first);ReleaseSource(second);}
 }
}