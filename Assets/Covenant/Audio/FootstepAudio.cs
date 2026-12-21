using UnityEngine;
namespace Covenant.Audio {
 public sealed class FootstepAudio:MonoBehaviour {
 [System.Serializable]public sealed class Surface {public PhysicsMaterial Material;public AudioClip[] Clips;}
 [SerializeField] SpatialAudioPool pool;[SerializeField] Surface[] surfaces;[SerializeField] AudioClip[] fallback;[SerializeField] LayerMask ground=-1;[SerializeField] float stride=1.5f;
 Vector3 previous;float distance;
 void OnEnable(){previous=transform.position;distance=0;}
 void Update(){var p=transform.position;var delta=p-previous;previous=p;delta.y=0;if(delta.magnitude>5){distance=0;return;}distance+=delta.magnitude;if(distance<Mathf.Max(.1f,stride))return;distance=0;if(!Physics.Raycast(p+Vector3.up*.3f,Vector3.down,out var hit,1.5f,ground,QueryTriggerInteraction.Ignore))return;var clips=fallback;foreach(var s in surfaces??System.Array.Empty<Surface>())if(s!=null&&s.Material==hit.collider.sharedMaterial){clips=s.Clips;break;}if(pool!=null&&clips!=null&&clips.Length>0)pool.Play(clips[Random.Range(0,clips.Length)],hit.point,.7f,Random.Range(.9f,1.1f));}
 }
}