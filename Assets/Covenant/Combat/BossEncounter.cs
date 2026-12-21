using System;
using System.Collections.Generic;
using UnityEngine;
namespace Covenant.Combat {
 public interface IEncounterPresentation {void EnterPhase(BossPhase phase);void Resolve(CombatOutcome outcome);}
 public sealed class BossEncounter:MonoBehaviour {
 [SerializeField] BossDefinition definition;
 [SerializeField] Combatant boss; [SerializeField] AttackController attacks;
 [SerializeField] BossMusic music;
 [SerializeField] MonoBehaviour presentation;
 readonly HashSet<string> conditions=new HashSet<string>();
 int index=-1;float elapsed,previousPosition;int previousCycle;bool armed;
 public bool Running=>index>=0;
 public BossPhase Current=>Running?definition.Phases[index]:null;
 public CombatOutcome Outcome{get;private set;}
 public bool Begin(){
 if(Running||boss==null||!boss.Active||definition==null||definition.Phases==null||definition.Phases.Length==0||music==null||definition.Track==null)return false;
 foreach(var phase in definition.Phases){if(phase==null)return false;if(phase.Sync!=PhaseSync.CombatDriven&&!string.IsNullOrEmpty(phase.MusicCue)&&FindCue(phase.MusicCue)<0)return false;}
 if(!music.StartTrack(definition.Track,definition.LoopStart,definition.LoopEnd))return false;
 conditions.Clear();Outcome=CombatOutcome.Active;previousPosition=0;previousCycle=0;Enter(0);return true;
 }
 public void SetCondition(string id,bool value){if(string.IsNullOrEmpty(id))return;if(value)conditions.Add(id);else conditions.Remove(id);}
 void Enter(int next){index=next;elapsed=0;armed=false;if(attacks!=null)attacks.SetPhaseAbilities(Current.Abilities??Array.Empty<AttackDefinition>());(presentation as IEncounterPresentation)?.EnterPhase(Current);}
 float FindCue(string id){if(definition.Cues!=null)foreach(var cue in definition.Cues)if(cue!=null&&cue.Id==id&&cue.Seconds>=0&&cue.Seconds<definition.Track.length)return cue.Seconds;return -1;}
 void Update(){
 if(!Running)return;if(!boss.Active){Finish(boss.Outcome==CombatOutcome.Active?CombatOutcome.Defeated:boss.Outcome);return;}
 if(Time.deltaTime<=0)return;elapsed+=Time.deltaTime;
 float position=music.Position;int cycle=music.Cycle;
 if(index+1<definition.Phases.Length){
 var next=definition.Phases[index+1];
 bool ready=boss.Health<=100*next.HealthThreshold&&elapsed>=next.MinimumSeconds&&(string.IsNullOrEmpty(next.RequiredCondition)||conditions.Contains(next.RequiredCondition));
 float cue=FindCue(next.MusicCue);
 bool crossed=cue<0||(cycle==previousCycle?previousPosition<=cue&&position>=cue:cue>=previousPosition||cue<=position||cycle>previousCycle+1);
 if(next.Sync==PhaseSync.CombatDriven&&ready||next.Sync==PhaseSync.MusicDriven&&crossed||next.Sync==PhaseSync.Hybrid&&(armed||ready)&&crossed)Enter(index+1);
 else if(ready)armed=true;
 }
 previousPosition=position;previousCycle=cycle;
 }
 [Serializable] public sealed class SavedEncounter {public int Phase,Cycle;public float Elapsed,Position;public bool Armed;public CombatOutcome Outcome;public string[] Conditions;}
 public SavedEncounter Capture()=>new SavedEncounter{Phase=index,Cycle=music==null?0:music.Cycle,Elapsed=elapsed,Position=music==null?0:music.Position,Armed=armed,Outcome=Outcome,Conditions=new List<string>(conditions).ToArray()};
 public void Validate(SavedEncounter s){if(s==null||s.Phase< -1||s.Cycle<0||float.IsNaN(s.Elapsed)||float.IsInfinity(s.Elapsed)||s.Elapsed<0||float.IsNaN(s.Position)||float.IsInfinity(s.Position)||s.Position<0||!Enum.IsDefined(typeof(CombatOutcome),s.Outcome)||s.Phase>=0&&(definition==null||definition.Phases==null||s.Phase>=definition.Phases.Length||definition.Track==null||s.Position>=definition.Track.length||music==null||s.Outcome!=CombatOutcome.Active))throw new ArgumentException("Invalid encounter snapshot");}
 public void Restore(SavedEncounter s){Validate(s);music?.StopTrack();attacks?.ClearPhaseAbilities();index=s.Phase;elapsed=s.Elapsed;armed=s.Armed;Outcome=s.Outcome;conditions.Clear();foreach(var c in s.Conditions??Array.Empty<string>())conditions.Add(c);if(Running){if(!music.StartTrack(definition.Track,definition.LoopStart,definition.LoopEnd))throw new InvalidOperationException("Cannot restore boss track");music.RestorePosition(s.Position,s.Cycle);previousPosition=s.Position;previousCycle=s.Cycle;attacks?.SetPhaseAbilities(Current.Abilities??Array.Empty<AttackDefinition>());}}
 public bool Finish(CombatOutcome outcome){if(!Running||outcome==CombatOutcome.Active)return false;Outcome=outcome;index=-1;if(attacks!=null)attacks.ClearPhaseAbilities();music.StopTrack();(presentation as IEncounterPresentation)?.Resolve(outcome);return true;}
 void OnDisable(){if(Running)Finish(CombatOutcome.Escaped);}
 }
}