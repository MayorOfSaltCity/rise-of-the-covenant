using NUnit.Framework;
using UnityEngine;
using System.Reflection;
namespace Covenant.Navigation.Tests {
 public sealed class WorldMapTests {
 GameObject obj;WorldMap map;WorldMapDefinition def;
 [SetUp]public void Setup(){obj=new GameObject();map=obj.AddComponent<WorldMap>();def=ScriptableObject.CreateInstance<WorldMapDefinition>();def.Locations=new[]{new MapLocation{Id="a",InitiallyKnown=true},new MapLocation{Id="b",InitiallyKnown=true},new MapLocation{Id="c",InitiallyKnown=true},new MapLocation{Id="hidden"}};def.Links=new[]{new MapLink{From="a",To="b",Cost=10},new MapLink{From="a",To="c",Cost=2,OneWay=true},new MapLink{From="c",To="b",Cost=2}};typeof(WorldMap).GetField("definition",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(map,def);}
 [TearDown]public void Cleanup(){Object.DestroyImmediate(obj);Object.DestroyImmediate(def);}
 [Test]public void CheapestRoute(){CollectionAssert.AreEqual(new[]{"a","c","b"},map.Route("a","b"));}
 [Test]public void OneWayRespected(){CollectionAssert.AreEqual(new[]{"b","a"},map.Route("b","a"));}
 [Test]public void DiscoveryPersists(){Assert.IsFalse(map.Known("hidden"));map.Arrive("hidden");var saved=map.Capture();map.Arrive("a");map.Restore(saved);Assert.AreEqual("hidden",map.Current);Assert.IsTrue(map.Known("hidden"));}
 [Test]public void UnknownWaypointRejected(){Assert.IsFalse(map.SetWaypoint("hidden"));}
 }
}