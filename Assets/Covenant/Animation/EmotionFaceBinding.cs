using UnityEngine;
namespace Covenant.Animation {
 public sealed class EmotionFaceBinding:MonoBehaviour {
 [SerializeField] FacialPose face;
 public void Apply(float anger,float fear,float joy,float sadness){if(face==null)return;face.Set("anger",anger);face.Set("fear",fear);face.Set("joy",joy);face.Set("sadness",sadness);}
 }
}