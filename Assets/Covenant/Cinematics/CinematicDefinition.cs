using System;
using UnityEngine;
using UnityEngine.Playables;
namespace Covenant.Cinematics {
 [Serializable] public sealed class CinematicCue { [Min(0)] public double Seconds; public string Id; public bool RequiredOnSkip; }
 [CreateAssetMenu(menuName="Covenant/Cinematic")]
 public sealed class CinematicDefinition:ScriptableObject {
 public string Id; public PlayableAsset Timeline; public string[] RequiredConditions; public CinematicCue[] Cues;
 public bool AllowSkip=true,LockPlayer=true; public string AlternativeId;
 }
 public interface ICinematicContext {bool Check(string condition);void Execute(string cue);void Restore();}
 }