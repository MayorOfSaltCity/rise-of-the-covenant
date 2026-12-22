using UnityEngine;
using Covenant.Core;
namespace Covenant.Characters {
 public sealed class PlayerMotionInput:MonoBehaviour,IMotionSource {
  Vector2 move;bool run,sprint,jump;
  public void SetMove(Vector2 value){move=Vector2.ClampMagnitude(value,1);}
  public void SetRun(bool value){run=value;}
  public void SetSprint(bool value){sprint=value;}
  public void Jump(){jump=true;}
  public MotionIntent ReadMotion(){
   var life=GameLifecycle.Instance;
   if(life==null||!life.Modes.AcceptsMovement){Clear();return default;}
   var result=new MotionIntent(move,run,sprint,jump);jump=false;return result;
  }
  public void Clear(){move=Vector2.zero;run=sprint=jump=false;}
  void OnDisable(){Clear();}
  void OnApplicationFocus(bool focused){if(!focused)Clear();}
 }
}