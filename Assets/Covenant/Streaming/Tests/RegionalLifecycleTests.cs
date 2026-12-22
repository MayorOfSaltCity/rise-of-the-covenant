using NUnit.Framework;
using UnityEngine;
namespace Covenant.Streaming.Tests {
 public sealed class RegionalLifecycleTests {
 [Test]public void PredictionApproachesRegion(){var b=new Bounds(new Vector3(100,0,0),new Vector3(20,20,20));Assert.AreEqual(70,RegionStreamer.PredictedDistance(b,Vector3.zero,new Vector3(10,0,0),2),.001);}
 [Test]public void AbstractNeedsAdvanceOnce(){var r=new AbstractPopulation.Resident();AbstractPopulation.Advance(r,0,true);AbstractPopulation.Advance(r,3600,true);Assert.AreEqual(4,r.Hunger);Assert.AreEqual(6,r.Thirst);AbstractPopulation.Advance(r,3600,true);Assert.AreEqual(4,r.Hunger);AbstractPopulation.Advance(r,7200,false);Assert.AreEqual(4,r.Hunger);}
 }
}