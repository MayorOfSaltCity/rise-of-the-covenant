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
   if(life==null||!life.Modes.AcceptsMovement||GetComponent<IrenInteraction>()?.PanelOpen==true){Clear();return default;}
   var result=new MotionIntent(move,run,sprint,jump);jump=false;return result;
  }
  public void Clear(){move=Vector2.zero;run=sprint=jump=false;}
  void OnDisable(){Clear();}
  void OnApplicationFocus(bool focused){if(!focused)Clear();}
  void Update(){
   var life=GameLifecycle.Instance;
   if(life==null||!life.Modes.AcceptsMovement||GetComponent<IrenInteraction>()?.PanelOpen==true){Clear();return;}
   float x=(Input.GetKey(KeyCode.D)||Input.GetKey(KeyCode.RightArrow)?1:0)-(Input.GetKey(KeyCode.A)||Input.GetKey(KeyCode.LeftArrow)?1:0);
   float y=(Input.GetKey(KeyCode.W)||Input.GetKey(KeyCode.UpArrow)?1:0)-(Input.GetKey(KeyCode.S)||Input.GetKey(KeyCode.DownArrow)?1:0);
   SetMove(new Vector2(x,y));
   SetRun(Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift));
   SetSprint(Input.GetKey(KeyCode.LeftControl)||Input.GetKey(KeyCode.RightControl)||Input.GetKey(KeyCode.LeftAlt)||Input.GetKey(KeyCode.RightAlt));
   if(Input.GetKeyDown(KeyCode.Space))Jump();
  }
 }
}