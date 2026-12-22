using UnityEngine;
using Covenant.Combat;
namespace Covenant.Animation {
 public sealed class CombatEmotionFace:MonoBehaviour {
 [SerializeField] MonoBehaviour source;[SerializeField] FacialPose face;
 void Update(){if(face==null)return;if(!(source is ICombatEmotionSource)){foreach(var c in GetComponents<MonoBehaviour>())if(c is ICombatEmotionSource){source=c;break;}}if(source is ICombatEmotionSource s){var e=s.ReadEmotion();face.Set("anger",e.Anger);face.Set("fear",e.Fear);face.Set("sadness",e.Grief);}}
 }
}