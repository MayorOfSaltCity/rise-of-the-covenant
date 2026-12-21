using NUnit.Framework;
using UnityEngine;
namespace Covenant.Spawning.Tests {
 public sealed class SpawnRegistryTests {
 SpawnDefinition definition;
 [SetUp]public void Setup(){definition=ScriptableObject.CreateInstance<SpawnDefinition>();definition.Id="test";definition.DelaySeconds=10;}
 [TearDown]public void Cleanup(){Object.DestroyImmediate(definition);}
 [Test]public void PendingLootSurvivesSnapshotAndClearsOnConsumption(){var r=new SpawnRegistry();r.Activate("a",definition,0).PendingLoot="loot";var restored=new SpawnRegistry();restored.Restore(r.Capture());Assert.AreEqual("loot",restored.Get("a").PendingLoot);Assert.IsTrue(restored.Consume("a",definition,0));Assert.IsNull(restored.Get("a").PendingLoot);}
 [Test]public void NeverRespawns(){var r=new SpawnRegistry();r.Activate("a",definition,0);r.Consume("a",definition,0);Assert.IsFalse(r.Eligible("a",definition,100));}
 [Test]public void TimedRespawn(){definition.Respawn=RespawnPolicy.Timed;var r=new SpawnRegistry();r.Activate("a",definition,0);r.Consume("a",definition,0);Assert.IsFalse(r.Eligible("a",definition,9));Assert.AreEqual(1,r.Activate("a",definition,10).Generation);}
 [Test]public void UniqueDefinition(){definition.Unique=true;var r=new SpawnRegistry();r.Activate("a",definition,0);Assert.IsFalse(r.Eligible("b",definition,0));}
 [Test]public void SnapshotRetainsConsumption(){var r=new SpawnRegistry();r.Activate("a",definition,0);r.Consume("a",definition,0);var restored=new SpawnRegistry();restored.Restore(r.Capture());Assert.IsFalse(restored.Eligible("a",definition,100));}
 }
}