using UnityEngine;
namespace Covenant.Characters.Actions {
 public sealed class ActionMotionSource:MonoBehaviour,IMotionSource {
  [SerializeField] MonoBehaviour source;
  [SerializeField] CharacterActions actions;
  public MotionIntent ReadMotion(){
   if(!(source is IMotionSource input)||ReferenceEquals(source,this))return default;
   var intent=input.ReadMotion();
   if(actions==null)return intent;
   if(!actions.Condition.Conscious||!actions.State.CanMove)return default;
   bool restricted=actions.State.Body==BodyAction.Eating||actions.State.Body==BodyAction.Drinking||actions.State.Posture==Posture.Crouching;
   bool stamina=actions.Condition.Stamina>0;
   return new MotionIntent(intent.Move,!restricted&&stamina&&intent.Run,!restricted&&stamina&&intent.Sprint,!restricted&&stamina&&intent.Jump);
  }
 }
}