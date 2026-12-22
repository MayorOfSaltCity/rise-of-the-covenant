using UnityEngine;
namespace Covenant.Animation {
 public sealed class FacialPose:MonoBehaviour {
 [System.Serializable]public sealed class Channel {public string Name;public string BlendShape;[System.NonSerialized]public float Target;}
 [SerializeField] SkinnedMeshRenderer face;[SerializeField] Channel[] channels;[SerializeField] float speed=8;
 public void Set(string channel,float intensity){foreach(var c in channels??System.Array.Empty<Channel>())if(c!=null&&c.Name==channel)c.Target=Mathf.Clamp01(intensity)*100;}
 void LateUpdate(){if(face==null||face.sharedMesh==null)return;foreach(var c in channels??System.Array.Empty<Channel>()){if(c==null)continue;int i=face.sharedMesh.GetBlendShapeIndex(c.BlendShape);if(i>=0)face.SetBlendShapeWeight(i,Mathf.Lerp(face.GetBlendShapeWeight(i),c.Target,1-Mathf.Exp(-speed*Time.deltaTime)));}}
 }
}