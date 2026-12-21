using UnityEngine;
namespace Covenant.Streaming {
 public sealed class RegionalTerrain:MonoBehaviour,IRegionalSimulation {
 [SerializeField] Terrain[] terrains;[SerializeField] float fullDetail=80,reducedDetail=20,fullPixelError=5,reducedPixelError=20;
 public void SetSimulationLevel(SimulationLevel level){foreach(var t in terrains??System.Array.Empty<Terrain>()){if(t==null)continue;t.drawTreesAndFoliage=level!=SimulationLevel.Abstract;t.detailObjectDistance=level==SimulationLevel.Full?fullDetail:level==SimulationLevel.Reduced?reducedDetail:0;t.heightmapPixelError=level==SimulationLevel.Full?fullPixelError:reducedPixelError;}}
 }
}