using UnityEngine;
using Covenant.Core;
namespace Covenant.Characters {
 public sealed class OrbitCamera:MonoBehaviour {
  [SerializeField] Transform target;
  [SerializeField] Vector3 offset=new Vector3(0,1.5f,0);
  [SerializeField,Min(.1f)] float distance=4,radius=.2f,sensitivity=.15f;
  [SerializeField] LayerMask obstacles;
  float yaw,pitch=15;
  public void AddLook(Vector2 delta){var life=GameLifecycle.Instance;if(life==null||!life.Modes.AcceptsMovement)return;yaw+=delta.x*sensitivity;pitch=Mathf.Clamp(pitch-delta.y*sensitivity,-30,70);}
  void LateUpdate(){if(target==null)return;var life=GameLifecycle.Instance;if(life==null||!life.Modes.AcceptsMovement)return;var pivot=target.position+offset;var rotation=Quaternion.Euler(pitch,yaw,0);var back=rotation*Vector3.back;float d=distance;if(Physics.SphereCast(pivot,radius,back,out var hit,distance,obstacles,QueryTriggerInteraction.Ignore))d=Mathf.Max(.1f,hit.distance-.05f);transform.SetPositionAndRotation(pivot+back*d,rotation);}
  void Update(){if(Input.GetMouseButton(1))AddLook(new Vector2(Input.GetAxisRaw("Mouse X"),Input.GetAxisRaw("Mouse Y")));}
 }
}