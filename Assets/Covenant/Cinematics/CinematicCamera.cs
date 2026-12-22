using UnityEngine;
namespace Covenant.Cinematics {
 public sealed class CinematicCamera:MonoBehaviour {
 [SerializeField] Camera camera;
 Transform target; Vector3 offset; float speed; bool tracking;
 public void Track(Transform subject,Vector3 localOffset,float damping){target=subject;offset=localOffset;speed=Mathf.Max(.01f,damping);tracking=subject!=null;}
 public void StopTracking(){tracking=false;target=null;}
 void LateUpdate(){if(!tracking||target==null||camera==null)return;float t=1-Mathf.Exp(-speed*Time.deltaTime);camera.transform.position=Vector3.Lerp(camera.transform.position,target.TransformPoint(offset),t);var d=target.position-camera.transform.position;if(d.sqrMagnitude>.001f)camera.transform.rotation=Quaternion.Slerp(camera.transform.rotation,Quaternion.LookRotation(d),t);}
 }
}