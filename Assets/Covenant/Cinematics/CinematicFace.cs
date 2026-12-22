using UnityEngine;
namespace Covenant.Cinematics {
 public sealed class CinematicFace:MonoBehaviour {
 [SerializeField] SkinnedMeshRenderer mesh;
 [SerializeField] string shape;
 [SerializeField,Range(0,100)] float weight;
 int index=-1;
 void Awake(){if(mesh!=null&&mesh.sharedMesh!=null)index=mesh.sharedMesh.GetBlendShapeIndex(shape);}
 public void SetWeight(float value){weight=Mathf.Clamp(value,0,100);}
 void LateUpdate(){if(index>=0&&mesh!=null&&mesh.isVisible)mesh.SetBlendShapeWeight(index,weight);}
 }
}