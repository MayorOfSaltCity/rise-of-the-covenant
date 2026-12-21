using UnityEngine;
namespace Covenant.Animation {
 [RequireComponent(typeof(Animator))]
 public sealed class HumanoidIK:MonoBehaviour {
 [SerializeField] LayerMask ground;[SerializeField] float reach=.6f,sole=.08f;[SerializeField] Transform leftGrip,rightGrip;[Range(0,1)]public float FootWeight=1,GripWeight=1;
 Animator animator;
 void Awake(){animator=GetComponent<Animator>();}
 void OnAnimatorIK(int layer){if(!animator.isHuman)return;Foot(AvatarIKGoal.LeftFoot);Foot(AvatarIKGoal.RightFoot);Hand(AvatarIKGoal.LeftHand,leftGrip);Hand(AvatarIKGoal.RightHand,rightGrip);}
 void Foot(AvatarIKGoal goal){var p=animator.GetIKPosition(goal);bool hit=Physics.Raycast(p+Vector3.up*reach,Vector3.down,out var h,reach*2,ground,QueryTriggerInteraction.Ignore);float w=hit?FootWeight:0;animator.SetIKPositionWeight(goal,w);animator.SetIKRotationWeight(goal,w);if(!hit)return;animator.SetIKPosition(goal,h.point+h.normal*sole);animator.SetIKRotation(goal,Quaternion.FromToRotation(Vector3.up,h.normal)*animator.GetIKRotation(goal));}
 void Hand(AvatarIKGoal goal,Transform grip){float w=grip==null?0:GripWeight;animator.SetIKPositionWeight(goal,w);animator.SetIKRotationWeight(goal,w);if(grip==null)return;animator.SetIKPosition(goal,grip.position);animator.SetIKRotation(goal,grip.rotation);}
 public void SetGrips(Transform left,Transform right){leftGrip=left;rightGrip=right;}
 }
}