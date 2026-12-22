using System;
using UnityEngine;
namespace Covenant.Combat {
 public enum PhaseSync { CombatDriven,MusicDriven,Hybrid }
 [Serializable] public sealed class MusicCue {public string Id;[Min(0)] public float Seconds;}
 [Serializable] public sealed class BossPhase {
 public string Id;
 [Range(0,1)] public float HealthThreshold=1;
 [Min(0)] public float MinimumSeconds;
 public string RequiredCondition,MusicCue;
 public PhaseSync Sync=PhaseSync.Hybrid;
 public AttackDefinition[] Abilities;
 public string EnvironmentCue,CinematicCue;
 }
 [CreateAssetMenu(menuName="Covenant/Combat/Boss encounter")]
 public sealed class BossDefinition:ScriptableObject {
 public string EncounterId,SongTitle;
 public AudioClip Track; [Min(0)] public float LoopStart,LoopEnd;
 public MusicCue[] Cues;
 public BossPhase[] Phases;
 }
}