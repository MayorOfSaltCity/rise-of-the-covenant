using UnityEngine;
namespace Covenant.Characters {
 public sealed class MeshDetail:MonoBehaviour {
  [SerializeField] SkinnedMeshRenderer skin;
  [SerializeField,Min(0)] float response=12;
  float[] targets;
  void Awake(){if(skin!=null&&skin.sharedMesh!=null){targets=new float[skin.sharedMesh.blendShapeCount];for(int i=0;i<targets.Length;i++)targets[i]=skin.GetBlendShapeWeight(i);}}
  public bool SetDetail(string shape,float weight){if(targets==null||string.IsNullOrEmpty(shape))return false;int i=skin.sharedMesh.GetBlendShapeIndex(shape);if(i<0||i>=targets.Length)return false;targets[i]=Mathf.Clamp(weight,0,100);return true;}
  void LateUpdate(){if(targets==null||skin==null||!skin.isVisible)return;float blend=1-Mathf.Exp(-response*Time.deltaTime);for(int i=0;i<targets.Length;i++)skin.SetBlendShapeWeight(i,Mathf.Lerp(skin.GetBlendShapeWeight(i),targets[i],blend));}
 }
}