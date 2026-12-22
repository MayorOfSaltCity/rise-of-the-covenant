using UnityEngine;
namespace Covenant.Animation {
 public sealed class ImpactDeformation:MonoBehaviour {
 [SerializeField] SkinnedMeshRenderer mesh;[SerializeField] string shape="impact";[SerializeField,Min(.01f)]float recovery=5;float weight;
 public void Impact(float intensity){weight=Mathf.Max(weight,Mathf.Clamp01(intensity)*100);}
 void LateUpdate(){if(mesh==null||mesh.sharedMesh==null)return;int index=mesh.sharedMesh.GetBlendShapeIndex(shape);if(index<0)return;mesh.SetBlendShapeWeight(index,weight);weight=Mathf.MoveTowards(weight,0,recovery*100*Time.deltaTime);}
 void OnDisable(){weight=0;if(mesh!=null&&mesh.sharedMesh!=null){int i=mesh.sharedMesh.GetBlendShapeIndex(shape);if(i>=0)mesh.SetBlendShapeWeight(i,0);}}
 }
}