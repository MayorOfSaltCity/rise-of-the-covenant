using UnityEngine;
namespace Covenant.Streaming {
 [CreateAssetMenu(menuName="Covenant/Streaming Region")]
 public sealed class RegionDefinition:ScriptableObject {public string Id,Scene;public Bounds WorldBounds;[Min(0)]public float PreloadDistance=80;[Min(0)]public float UnloadDistance=120;}
 public enum SimulationLevel {Full,Reduced,Abstract}
 public interface IRegionalSimulation {void SetSimulationLevel(SimulationLevel level);}
}