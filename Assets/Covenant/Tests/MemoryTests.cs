using System;
using NUnit.Framework;
using Covenant.WorldMemory;
namespace Covenant.Tests {
public class MemoryTests {
 [Test] public void KnowledgeRequiresProvenance(){
 var m=new MemoryModel();var id=Guid.NewGuid();var t=DateTimeOffset.UnixEpoch;
 m.Add(new Memory(id,"mine","keeper","village",t,"location"));
 Assert.IsFalse(m.Knows("Iren",id));
 m.Share("keeper","Iren",id,t);
 Assert.IsTrue(m.Knows("Iren",id));
 }
 [Test] public void WorldSaveRoundTrips(){
 var w=new WorldMind();var id=Guid.NewGuid();
 w.Memory.Add(new Memory(id,"mine","keeper","village",DateTimeOffset.UnixEpoch,"location"));
 Assert.IsTrue(WorldMind.Load(w.Save()).Memory.Knows("keeper",id));
 }
}}
