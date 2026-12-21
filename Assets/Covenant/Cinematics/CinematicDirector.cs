using System;
using UnityEngine;
using UnityEngine.Playables;
using Covenant.Core;
namespace Covenant.Cinematics {
 [RequireComponent(typeof(PlayableDirector))]
 public sealed class CinematicDirector:MonoBehaviour {
 [SerializeField] MonoBehaviour contextSource;
 PlayableDirector director; CinematicDefinition active; bool[] fired; GameMode previous; bool ownsMode; double last;
 ICinematicContext Context=>contextSource as ICinematicContext;
 public bool Running=>active!=null;
 public string ActiveId=>active==null?null:active.Id;
 void Awake(){director=GetComponent<PlayableDirector>();director.playOnAwake=false;director.timeUpdateMode=DirectorUpdateMode.GameTime;director.extrapolationMode=DirectorWrapMode.None;}
 public bool Begin(CinematicDefinition definition){
 if(Running||definition==null||definition.Timeline==null||Context==null)return false;
 foreach(var condition in definition.RequiredConditions??Array.Empty<string>())if(!Context.Check(condition))return false;
 foreach(var cue in definition.Cues??Array.Empty<CinematicCue>())if(cue==null||cue.Seconds<0||double.IsNaN(cue.Seconds)||cue.Seconds>definition.Timeline.duration)return false;
 var lifecycle=GameLifecycle.Instance;if(lifecycle==null)return false;previous=lifecycle.Modes.Current;
 ownsMode=definition.LockPlayer;if(ownsMode&&!lifecycle.Enter(GameMode.Cinematic))return false;
 active=definition;fired=new bool[(definition.Cues??Array.Empty<CinematicCue>()).Length];last=0;
 director.playableAsset=definition.Timeline;director.time=0;director.Play();Dispatch(0,false);return true;
 }
 void Update(){if(!Running||Time.timeScale==0)return;double now=director.time;Dispatch(now,false);last=now;if(now>=director.duration||director.state!=PlayState.Playing)Finish(false);}
 void Dispatch(double now,bool skip){var cues=active.Cues??Array.Empty<CinematicCue>();while(true){int best=-1;for(int i=0;i<cues.Length;i++)if(!fired[i]&&(skip?cues[i].RequiredOnSkip:cues[i].Seconds<=now)&&(best<0||cues[i].Seconds<cues[best].Seconds))best=i;if(best<0)break;fired[best]=true;Context.Execute(cues[best].Id);}}
 public bool Skip(){if(!Running||!active.AllowSkip)return false;Finish(true);return true;}
 public void Finish(bool skipped){if(!Running)return;try{if(skipped)Dispatch(director.duration,true);else Dispatch(director.time,false);}finally{active=null;director.Stop();try{Context.Restore();}finally{if(ownsMode&&GameLifecycle.Instance!=null&&GameLifecycle.Instance.Modes.Current==GameMode.Cinematic)GameLifecycle.Instance.Enter(previous==GameMode.Combat?GameMode.Combat:GameMode.Exploration);ownsMode=false;}}}
 void OnDisable(){if(Running)Finish(false);}
 }
}