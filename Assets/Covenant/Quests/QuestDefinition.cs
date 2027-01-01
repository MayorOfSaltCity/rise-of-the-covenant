using System;
using UnityEngine;
namespace Covenant.Quests {
 public enum QuestStatus { Active, Ready, Completed, Failed }
 public enum ObjectiveKind { Defeat, Collect, Talk, Visit, Interact, WorldEvent }
 [Serializable] public sealed class QuestObjective {public string Id,Target;public ObjectiveKind Kind;[Min(1)]public int Count=1;}
 [Serializable] public sealed class QuestReward {public string ItemId;[Min(1)]public int Quantity=1;}
 [Serializable] public sealed class QuestCivicImpact {public string Settlement,Witness,Subject;public CivicIncidentKind Kind;}
 public sealed class CommittedCivicImpact {public string Receipt;public QuestCivicImpact Impact;}
 [Serializable] public sealed class QuestOutcome {public string Id;public QuestReward[] Items;public long Gold;public string[] Unlocks,Locks,RequiredFlags,ForbiddenFlags,SetFlags,ClearFlags;public QuestCivicImpact[] CivicImpacts;public bool OverrideTrustDelta;[Range(-100,100)]public int TrustDelta;}
 public sealed class CommittedQuestTrust {public string Receipt,Giver,Outcome;public int Delta;}
 [CreateAssetMenu(menuName="Covenant/Quest")]
 public sealed class QuestDefinition:ScriptableObject {
 public string Id,GiverId,Title,Description,Faction,Lore,MusicSource; public int MinimumLoyalty; [Min(0)] public int MinimumLevel;public string[] Prerequisites,RequiredFlags,ForbiddenFlags;public bool RequiresUnlock;public QuestObjective[] Objectives;public QuestOutcome[] Outcomes;public QuestOutcome UnsuccessfulOutcome;public string ContinuationQuestId;[Min(0)]public float DeadlineSeconds;
 }
 [Serializable] public sealed class QuestState {public string Id,Outcome;public QuestStatus Status;public int[] Progress;public double Deadline,ResolvedAt;public string ResolutionReason;}
 [Serializable] public sealed class QuestSnapshot {public QuestState[] States;public string[] EventIds,Unlocked,Locked,Flags;public double Clock;}
}