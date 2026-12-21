using System;
using UnityEngine;
using Covenant.Combat;
namespace Covenant.Cinematics {
 [Serializable] public sealed class EncounterScene {public string Cue;public CinematicDefinition Scene;}
 public sealed class BossCinematicBridge:MonoBehaviour,IEncounterPresentation {
 [SerializeField] CinematicDirector director;[SerializeField] CinematicContext context;[SerializeField] EncounterScene[] scenes;
 public void EnterPhase(BossPhase phase){if(context!=null&&!string.IsNullOrEmpty(phase.EnvironmentCue))context.Execute(phase.EnvironmentCue);Play(phase.CinematicCue);}
 public void Resolve(CombatOutcome outcome){Play(outcome.ToString());}
 void Play(string cue){if(string.IsNullOrEmpty(cue)||director==null)return;foreach(var scene in scenes??Array.Empty<EncounterScene>())if(scene!=null&&scene.Cue==cue){director.Begin(scene.Scene);return;}}
 }
}