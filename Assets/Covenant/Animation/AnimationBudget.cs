using UnityEngine;
using Covenant.Streaming;
namespace Covenant.Animation {
 public sealed class AnimationBudget:MonoBehaviour,IRegionalSimulation {
 [SerializeField] Animator animator;[SerializeField] HumanoidIK ik;[SerializeField] FacialPose face;
 void Awake(){if(animator==null)animator=GetComponentInChildren<Animator>(true);}
 public void SetSimulationLevel(SimulationLevel level){bool full=level==SimulationLevel.Full;if(animator!=null){animator.enabled=true;animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;}if(ik!=null)ik.enabled=full;if(face!=null)face.enabled=full;}
 }
}
