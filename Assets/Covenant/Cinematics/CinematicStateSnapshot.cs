using UnityEngine;
namespace Covenant.Cinematics {
 public sealed class CinematicStateSnapshot:MonoBehaviour {
 [SerializeField] Camera camera;[SerializeField] Behaviour[] suspend;
 Vector3 position;Quaternion rotation;float fov;bool[] enabledStates;bool captured;
 public void Capture(){if(captured)return;captured=true;if(camera!=null){position=camera.transform.position;rotation=camera.transform.rotation;fov=camera.fieldOfView;}enabledStates=new bool[suspend==null?0:suspend.Length];for(int i=0;i<enabledStates.Length;i++)if(suspend[i]!=null){enabledStates[i]=suspend[i].enabled;suspend[i].enabled=false;}}
 public void Restore(){if(!captured)return;captured=false;if(camera!=null){camera.transform.SetPositionAndRotation(position,rotation);camera.fieldOfView=fov;}for(int i=0;i<enabledStates.Length;i++)if(suspend[i]!=null)suspend[i].enabled=enabledStates[i];}
 void OnDisable(){Restore();}
 }
}