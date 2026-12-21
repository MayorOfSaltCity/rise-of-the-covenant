using System;
using System.IO;
using NUnit.Framework;
using Covenant.Persistence;
namespace Covenant.Persistence.Tests {
 public sealed class SaveStorageTests {
 string root;SaveStorage storage;
 [SetUp] public void Setup(){root=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString());storage=new SaveStorage(root);}
 [TearDown] public void Cleanup(){Directory.Delete(root,true);}
 SaveDocument Doc(string value)=>new SaveDocument{Scene="scene",Entries=new[]{new SaveEntry{Key="npc",Payload=value}}};
 [Test] public void RoundTrip(){storage.Write("slot",Doc("memory"));Assert.AreEqual("memory",storage.Read("slot").Entries[0].Payload);}
 [Test] public void CorruptPrimaryRecoversBackup(){storage.Write("slot",Doc("first"));storage.Write("slot",Doc("second"));File.WriteAllText(Path.Combine(root,"slot.json"),"{}");Assert.AreEqual("first",storage.Read("slot").Entries[0].Payload);}
 [Test] public void RejectTraversal(){Assert.Throws<ArgumentException>(()=>storage.Write("../slot",Doc("x")));}
 [Test] public void UpgradeVersion(){Assert.AreEqual(2,SaveMigration.Upgrade(Doc("x")).Version);}
 }
}