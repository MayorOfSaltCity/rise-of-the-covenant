using UnityEngine;
using Covenant.Core;
namespace Covenant.Characters {
 public sealed class PlayerMotionInput:MonoBehaviour,IMotionSource {
  Vector2 move;bool run,sprint;int jumpFrame=-1;
  public void SetMove(Vector2 value){move=Vector2.ClampMagnitude(value,1);}
  public void SetRun(bool value){run=value;}
  public void SetSprint(bool value){sprint=value;}
  public void Jump(){jumpFrame=Time.frameCount;}
  public MotionIntent ReadMotion(){
   var life=GameLifecycle.Instance;
   if(!Application.isFocused||life==null||!life.Modes.AcceptsMovement||PlayerInteractionState.PanelOpen){Clear();return default;}
   float x=(Input.GetKey(KeyCode.D)||Input.GetKey(KeyCode.RightArrow)?1:0)-(Input.GetKey(KeyCode.A)||Input.GetKey(KeyCode.LeftArrow)?1:0);
   float y=(Input.GetKey(KeyCode.W)||Input.GetKey(KeyCode.UpArrow)?1:0)-(Input.GetKey(KeyCode.S)||Input.GetKey(KeyCode.DownArrow)?1:0);
   var keyboard=new Vector2(x,y);
   bool jump=Input.GetKeyDown(KeyCode.Space)||jumpFrame==Time.frameCount;
   jumpFrame=-1;
   return new MotionIntent(keyboard.sqrMagnitude>0?keyboard:move,run||Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift),sprint||Input.GetKey(KeyCode.LeftControl)||Input.GetKey(KeyCode.RightControl)||Input.GetKey(KeyCode.LeftAlt)||Input.GetKey(KeyCode.RightAlt),jump);
  }
  public void Clear(){move=Vector2.zero;run=sprint=false;jumpFrame=-1;}
  void OnDisable(){Clear();}
  void OnApplicationFocus(bool focused){Clear();}
 }
}
