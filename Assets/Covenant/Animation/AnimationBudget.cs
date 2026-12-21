using UnityEngine;
using Covenant.Streaming;
namespace Covenant.Animation {
 public sealed class AnimationBudget:MonoBehaviour,IRegionalSimulation {
 [SerializeField] Animator animator;[SerializeField] HumanoidIK ik;[SerializeField] FacialPose face;
 public void SetSimulationLevel(SimulationLevel level){bool full=level==SimulationLevel.Full;if(animator!=null){animator.enabled=level!=SimulationLevel.Abstract;animator.cullingMode=full?AnimatorCullingMode.AlwaysAnimate:AnimatorCullingMode.CullUpdateTransforms;}if(ik!=null)ik.enabled=full;if(face!=null)face.enabled=full;}
 }
}