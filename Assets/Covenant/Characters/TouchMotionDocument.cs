using UnityEngine;
using UnityEngine.UIElements;
namespace Covenant.Characters {
 [RequireComponent(typeof(UIDocument))]
 public sealed class TouchMotionDocument:MonoBehaviour {
  [SerializeField] PlayerMotionInput input;
  [SerializeField] OrbitCamera orbit;
  VisualElement root,stick,look,run,sprint,jump;
  int movePointer=-1,lookPointer=-1;Vector2 origin;
  void Update(){var next=GetComponent<UIDocument>().rootVisualElement;if(next==root)return;Unbind();root=next;if(root==null)return;
   stick=root.Q("move-stick");look=root.Q("look-area");run=root.Q("run");sprint=root.Q("sprint");jump=root.Q("jump");
   if(stick!=null){stick.RegisterCallback<PointerDownEvent>(MoveDown);stick.RegisterCallback<PointerMoveEvent>(MoveDrag);stick.RegisterCallback<PointerUpEvent>(MoveUp);stick.RegisterCallback<PointerCaptureOutEvent>(MoveLost);}
   if(look!=null){look.RegisterCallback<PointerDownEvent>(LookDown);look.RegisterCallback<PointerMoveEvent>(LookDrag);look.RegisterCallback<PointerUpEvent>(LookUp);look.RegisterCallback<PointerCaptureOutEvent>(LookLost);}
   if(run!=null)run.RegisterCallback<PointerDownEvent>(RunDown);if(sprint!=null)sprint.RegisterCallback<PointerDownEvent>(SprintDown);if(jump!=null)jump.RegisterCallback<PointerDownEvent>(JumpDown);
  }
  void MoveDown(PointerDownEvent e){if(movePointer!=-1)return;movePointer=e.pointerId;origin=e.localPosition;stick.CapturePointer(e.pointerId);e.StopPropagation();}
  void MoveDrag(PointerMoveEvent e){if(e.pointerId!=movePointer)return;float radius=Mathf.Max(1,Mathf.Min(stick.layout.width,stick.layout.height)*.5f);Vector2 d=((Vector2)e.localPosition-origin)/radius;input?.SetMove(new Vector2(d.x,-d.y));}
  void MoveUp(PointerUpEvent e){if(e.pointerId==movePointer){stick.ReleasePointer(e.pointerId);ResetMove();}}
  void MoveLost(PointerCaptureOutEvent e){if(e.pointerId==movePointer)ResetMove();}
  void ResetMove(){movePointer=-1;input?.SetMove(Vector2.zero);}
  void LookDown(PointerDownEvent e){if(lookPointer!=-1)return;lookPointer=e.pointerId;look.CapturePointer(e.pointerId);e.StopPropagation();}
  void LookDrag(PointerMoveEvent e){if(e.pointerId==lookPointer)orbit?.AddLook(e.deltaPosition);}
  void LookUp(PointerUpEvent e){if(e.pointerId==lookPointer){look.ReleasePointer(e.pointerId);lookPointer=-1;}}
  void LookLost(PointerCaptureOutEvent e){if(e.pointerId==lookPointer)lookPointer=-1;}
  bool running,sprinting;
  void RunDown(PointerDownEvent e){running=!running;input?.SetRun(running);}
  void SprintDown(PointerDownEvent e){sprinting=!sprinting;input?.SetSprint(sprinting);}
  void JumpDown(PointerDownEvent e){input?.Jump();}
  void OnDisable(){Unbind();root=null;input?.Clear();}
  void Unbind(){
   if(stick!=null){stick.UnregisterCallback<PointerDownEvent>(MoveDown);stick.UnregisterCallback<PointerMoveEvent>(MoveDrag);stick.UnregisterCallback<PointerUpEvent>(MoveUp);stick.UnregisterCallback<PointerCaptureOutEvent>(MoveLost);if(movePointer>=0&&stick.HasPointerCapture(movePointer))stick.ReleasePointer(movePointer);}
   if(look!=null){look.UnregisterCallback<PointerDownEvent>(LookDown);look.UnregisterCallback<PointerMoveEvent>(LookDrag);look.UnregisterCallback<PointerUpEvent>(LookUp);look.UnregisterCallback<PointerCaptureOutEvent>(LookLost);if(lookPointer>=0&&look.HasPointerCapture(lookPointer))look.ReleasePointer(lookPointer);}
   if(run!=null)run.UnregisterCallback<PointerDownEvent>(RunDown);if(sprint!=null)sprint.UnregisterCallback<PointerDownEvent>(SprintDown);if(jump!=null)jump.UnregisterCallback<PointerDownEvent>(JumpDown);
   ResetMove();lookPointer=-1;running=sprinting=false;input?.Clear();
  }
 }
}