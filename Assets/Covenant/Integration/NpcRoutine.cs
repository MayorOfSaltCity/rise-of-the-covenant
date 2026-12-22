using System;
using UnityEngine;
namespace Covenant.Integration {
 public enum NpcActivity {Idle,Work,Travel,Eat,Drink,Rest,Sleep,Socialise,Guard}
 [Serializable] public sealed class RoutineSlot { [Range(0,23.99f)] public float StartHour; public NpcActivity Activity;public Transform Destination;}
 public interface IWorldClock {float Hour{get;}}
 public sealed class NpcRoutine:MonoBehaviour {
 [SerializeField] MonoBehaviour clockSource;[SerializeField] RoutineSlot[] slots;
 public void Configure(MonoBehaviour clock,RoutineSlot[] schedule){clockSource=clock;slots=schedule;}
 public RoutineSlot Current(){if(!(clockSource is IWorldClock clock)||slots==null)return null;float hour=Mathf.Repeat(clock.Hour,24);RoutineSlot best=null,last=null;foreach(var slot in slots){if(slot==null)continue;if(last==null||slot.StartHour>last.StartHour)last=slot;if(slot.StartHour<=hour&&(best==null||slot.StartHour>best.StartHour))best=slot;}return best??last;}
 }
}