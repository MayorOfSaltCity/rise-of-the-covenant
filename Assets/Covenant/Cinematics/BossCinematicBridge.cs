using System;
using UnityEngine;
using Covenant.Combat;
namespace Covenant.Cinematics {
 [Serializable] public sealed class EncounterScene {public string Cue;public CinematicDefinition Scene;}
 public sealed class BossCinematicBridge:MonoBehaviour,IEncounterPresentation {
 [SerializeField] CinematicDirector director; [SerializeField] BossMusic music; readonly System.Collections.Generic.Queue<CinematicDefinition> pending=new System.Collections.Generic.Queue<CinematicDefinition>();[SerializeField] CinematicContext context;[SerializeField] EncounterScene[] scenes;
 public void EnterPhase(BossPhase phase){if(context!=null&&!string.IsNullOrEmpty(phase.EnvironmentCue))context.Execute(phase.EnvironmentCue);Play(phase.CinematicCue);}
 public void Resolve(CombatOutcome outcome){Play(outcome.ToString());}
 void Update(){if(director==null||director.Running||pending.Count==0)return;var scene=pending.Dequeue();if(music!=null&&music.Playing)director.BeginSynced(scene,music);else director.Begin(scene);} void OnDisable(){pending.Clear();} void Play(string cue){if(string.IsNullOrEmpty(cue)||director==null)return;foreach(var scene in scenes??Array.Empty<EncounterScene>())if(scene!=null&&scene.Cue==cue){if(pending.Count<8)pending.Enqueue(scene.Scene);return;}}
 }
}