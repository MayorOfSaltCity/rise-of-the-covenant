using UnityEngine;
using Covenant.Core;
namespace Covenant.Characters {
 public sealed class OrbitCamera:MonoBehaviour {
  [SerializeField] Transform target;
  [SerializeField] Vector3 offset=new Vector3(0,1.5f,0);
  [SerializeField,Min(.1f)] float distance=6,radius=.2f,sensitivity=.15f;
  [SerializeField] LayerMask obstacles=~0;
  float yaw,pitch=15;
  float resolvedDistance;
  bool distanceInitialized;
  [SerializeField,Min(.01f)] float recoverySpeed=8;
  public void SetTarget(Transform value){target=value;distanceInitialized=false;if(target!=null)yaw=target.eulerAngles.y;}
  public Vector3 PlanarForward=>Quaternion.Euler(0,yaw,0)*Vector3.forward;
  public void AddLook(Vector2 delta){var life=GameLifecycle.Instance;if(life==null||!life.Modes.AcceptsMovement||PlayerInteractionState.PanelOpen)return;yaw+=delta.x*sensitivity;pitch=Mathf.Clamp(pitch-delta.y*sensitivity,-30,70);}
  void LateUpdate(){if(target==null)return;var life=GameLifecycle.Instance;if(life==null||!life.Modes.AcceptsMovement)return;var pivot=target.position+offset;var rotation=Quaternion.Euler(pitch,yaw,0);var back=rotation*Vector3.back;float d=distance;
   // Ignore every collider belonging to the followed avatar, including streamed child meshes.
   foreach(var hit in Physics.SphereCastAll(pivot,radius,back,distance,obstacles,QueryTriggerInteraction.Ignore))
   {
    if(hit.collider==null||hit.transform==target||hit.transform.IsChildOf(target))continue;
    d=Mathf.Min(d,Mathf.Max(.1f,hit.distance-.05f));
   }
   // Retract immediately to avoid clipping; recover smoothly when the obstruction clears.
   if(!distanceInitialized){resolvedDistance=d;distanceInitialized=true;}
   else if(d<resolvedDistance)resolvedDistance=d;
   else resolvedDistance=Mathf.MoveTowards(resolvedDistance,d,recoverySpeed*Time.deltaTime);
   transform.SetPositionAndRotation(pivot+back*resolvedDistance,rotation);}
  void Update(){
   var life=GameLifecycle.Instance;if(!Application.isFocused||life==null||!life.Modes.AcceptsMovement||PlayerInteractionState.PanelOpen)return;
   float dt=Time.unscaledDeltaTime;
   yaw+=((Input.GetKey(KeyCode.RightArrow)?1:0)-(Input.GetKey(KeyCode.LeftArrow)?1:0))*90*dt;
   pitch=Mathf.Clamp(pitch+((Input.GetKey(KeyCode.DownArrow)?1:0)-(Input.GetKey(KeyCode.UpArrow)?1:0))*60*dt,-30,70);
   if(Input.GetKeyDown(KeyCode.Home)&&target!=null){yaw=target.eulerAngles.y;pitch=15;}
   float zoom=(Input.GetKey(KeyCode.Minus)||Input.GetKey(KeyCode.KeypadMinus)?1:0)-(Input.GetKey(KeyCode.Equals)||Input.GetKey(KeyCode.KeypadPlus)?1:0);
   distance=Mathf.Clamp(distance+zoom*4*dt-Input.mouseScrollDelta.y*.5f,2,12);
   if(Input.GetMouseButton(1))AddLook(new Vector2(Input.GetAxisRaw("Mouse X"),Input.GetAxisRaw("Mouse Y")));
  }
 }
}