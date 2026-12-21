using UnityEngine;
namespace Covenant.Characters {
 [RequireComponent(typeof(Animator))]
 public sealed class SkeletalAnimation:MonoBehaviour {
  [SerializeField] CharacterMotion motion;
  [SerializeField] string speedParameter="Speed",groundedParameter="Grounded",verticalParameter="VerticalSpeed";
  Animator animator;int speed,grounded,vertical;
  void Awake(){animator=GetComponent<Animator>();animator.applyRootMotion=false;speed=Animator.StringToHash(speedParameter);grounded=Animator.StringToHash(groundedParameter);vertical=Animator.StringToHash(verticalParameter);}
  void Update(){if(motion==null)return;var v=motion.Velocity;animator.SetFloat(speed,new Vector2(v.x,v.z).magnitude);animator.SetBool(grounded,motion.Grounded);animator.SetFloat(vertical,v.y);}
  public void SetLayerWeight(int layer,float weight){if(layer>=0&&layer<animator.layerCount)animator.SetLayerWeight(layer,Mathf.Clamp01(weight));}
 }
}