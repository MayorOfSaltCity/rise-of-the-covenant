using UnityEngine;
using Covenant.Streaming;
namespace Covenant.Animation
{
    // Compatibility component for existing prefabs. Animation no longer participates
    // in regional simulation or quality budgets.
    public sealed class AnimationBudget : MonoBehaviour
    {
        [SerializeField] Animator animator;
        [SerializeField] HumanoidIK ik;
        [SerializeField] FacialPose face;

        void OnEnable() => EnableAnimation();

        void EnableAnimation()
        {
            if (animator == null) animator = GetComponentInChildren<Animator>(true);
            if (animator != null)
            {
                animator.enabled = true;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.updateMode = AnimatorUpdateMode.Normal;
            }
            if (ik != null) ik.enabled = true;
            if (face != null) face.enabled = true;
        }

        // Retain the old callable entry point without allowing it to throttle animation.
        public void SetSimulationLevel(SimulationLevel level) => EnableAnimation();
    }
}
