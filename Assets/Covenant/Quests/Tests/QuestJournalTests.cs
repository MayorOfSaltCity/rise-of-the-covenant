using NUnit.Framework;
using UnityEngine;
using System.Reflection;
namespace Covenant.Quests.Tests {
 public sealed class QuestJournalTests {
 GameObject obj;QuestDefinition quest;QuestJournal journal;
 [SetUp]public void Setup(){obj=new GameObject();journal=obj.AddComponent<QuestJournal>();quest=ScriptableObject.CreateInstance<QuestDefinition>();quest.Id="q";quest.GiverId="npc";quest.DeadlineSeconds=10;quest.Objectives=new[]{new QuestObjective{Id="o",Target="enemy",Kind=ObjectiveKind.Defeat,Count=2}};typeof(QuestJournal).GetField("definitions",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(journal,new[]{quest});}
 [TearDown]public void Cleanup(){Object.DestroyImmediate(obj);Object.DestroyImmediate(quest);}
 [Test]public void DuplicateEventsDoNotAdvance(){Assert.IsTrue(journal.Accept("q","npc"));Assert.IsTrue(journal.Report("a",ObjectiveKind.Defeat,"enemy"));Assert.IsFalse(journal.Report("a",ObjectiveKind.Defeat,"enemy"));Assert.AreEqual(QuestStatus.Active,journal.Status("q"));journal.Report("b",ObjectiveKind.Defeat,"enemy");Assert.AreEqual(QuestStatus.Ready,journal.Status("q"));}
 [Test]public void DeadlinePersists(){journal.Accept("q","npc");journal.Advance(6);var saved=journal.Capture();journal.Restore(saved);journal.Advance(4);Assert.AreEqual(QuestStatus.Failed,journal.Status("q"));}
 }
}