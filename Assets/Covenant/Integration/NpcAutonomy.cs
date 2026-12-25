using UnityEngine;
using UnityEngine.AI;
using Covenant.Characters;
using Covenant.Characters.Actions;
using Covenant.Combat;
namespace Covenant.Integration {
 public sealed class NpcAutonomy:MonoBehaviour,IMotionSource {
 [SerializeField] NpcRoutine routine;[SerializeField] CharacterActions actions;[SerializeField] Combatant actor;[SerializeField] CombatTargeting targeting;[SerializeField] CombatNpcMotion combat;
 [SerializeField] MonoBehaviour activitySource; [SerializeField] NpcSimulationBudget budget; [SerializeField] bool acquireHostiles; [SerializeField] Transform foodDestination,waterDestination,restDestination;
 [SerializeField,Min(.1f)] float interval=.5f,arrivalDistance=1;
 NavMeshPath path;float next;MotionIntent intent;NpcActivity? current;
 // NavMeshPath allocates native Unity state, so construct it after serialization on the main thread.
 void Awake(){path=new NavMeshPath();}
 public void Configure(NpcRoutine schedule,CharacterActions characterActions,MonoBehaviour executor,NpcSimulationBudget simulationBudget=null){if(current.HasValue){(activitySource as INpcActivityExecutor)?.End(current.Value);current=null;}routine=schedule;actions=characterActions;activitySource=executor;budget=simulationBudget;next=0;intent=default;}
 public System.Func<RoutineSlot,RoutineSlot> OverrideRoutine;
 public System.Func<MotionIntent?> VoluntaryCombat;
 public System.Func<bool> ConversationHold;
 public MotionIntent ReadMotion(){
 if(actions==null||!actions.Condition.Conscious||(actor!=null&&(!actor.Active||actor.Staggered)))return default;
 if(Time.timeScale==0)return default;
 var voluntary=VoluntaryCombat?.Invoke();if(voluntary.HasValue){if(current.HasValue){(activitySource as INpcActivityExecutor)?.End(current.Value);current=null;}return voluntary.Value;}
 if(acquireHostiles&&actor!=null&&targeting!=null&&targeting.Target==null&&Time.time>=next)targeting.Acquire();
 if(targeting!=null&&targeting.Target!=null&&combat!=null){if(current.HasValue){(activitySource as INpcActivityExecutor)?.End(current.Value);current=null;}return combat.ReadMotion();}
 // A confirmed conversation owns locomotion immediately, before cached movement or duty/needs routing.
 if(ConversationHold?.Invoke()==true){intent=default;next=0;return intent;}
 if(Time.time<next)return intent;next=Time.time+interval*(budget==null?1:budget.IntervalMultiplier);intent=default;
 var slot=routine==null?null:routine.Current();if(OverrideRoutine!=null)slot=OverrideRoutine(slot);if(actions.Condition.Thirst>=75&&waterDestination!=null)slot=new RoutineSlot{Activity=NpcActivity.Drink,Destination=waterDestination};else if(actions.Condition.Hunger>=75&&foodDestination!=null)slot=new RoutineSlot{Activity=NpcActivity.Eat,Destination=foodDestination};else if(actions.Condition.Fatigue>=80&&restDestination!=null)slot=new RoutineSlot{Activity=NpcActivity.Rest,Destination=restDestination};if(slot==null)return intent;
 if(slot.Destination!=null&&Vector3.Distance(transform.position,slot.Destination.position)>arrivalDistance){if(current.HasValue){(activitySource as INpcActivityExecutor)?.End(current.Value);current=null;}if(NavMesh.SamplePosition(transform.position,out var start,1.25f,NavMesh.AllAreas)&&NavMesh.SamplePosition(slot.Destination.position,out var end,1.25f,NavMesh.AllAreas)&&NavMesh.CalculatePath(start.position,end.position,NavMesh.AllAreas,path)&&path.status==NavMeshPathStatus.PathComplete){foreach(var corner in path.corners){var d=corner-transform.position;d.y=0;if(d.sqrMagnitude<.16f)continue;intent=new MotionIntent(new Vector2(d.x,d.z).normalized,false,false,false);break;}}return intent;}
 if(current!=slot.Activity){if(current.HasValue)(activitySource as INpcActivityExecutor)?.End(current.Value);current=slot.Activity;(activitySource as INpcActivityExecutor)?.Begin(slot.Activity);}(activitySource as INpcActivityTick)?.Tick(slot.Activity);return intent;
 }
 void OnDisable(){if(current.HasValue)(activitySource as INpcActivityExecutor)?.End(current.Value);current=null;intent=default;}
 }
 public interface INpcActivityTick {void Tick(NpcActivity activity);}
 public interface INpcActivityExecutor {void Begin(NpcActivity activity);void End(NpcActivity activity);}
}