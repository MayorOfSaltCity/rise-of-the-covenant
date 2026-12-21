using UnityEngine;

namespace Covenant
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class HostileController : MonoBehaviour
    {
        public int Health { get; private set; } = 40;
        public int Damage = 8;
        public float DetectionRadius = 7f;
        public float AttackRange = 1.65f;
        public bool Alive => Health > 0;
        private CharacterController body;
        private float nextAttack;
        private Vector3 home;

        public void Setup() { body = GetComponent<CharacterController>(); home = transform.position; }

        public bool CanReach(IrenController player)
        {
            Vector3 from = transform.position + Vector3.up;
            Vector3 to = player.transform.position + Vector3.up;
            Vector3 delta = to - from;
            if (delta.magnitude > AttackRange) return false;
            if (Physics.Raycast(from, delta.normalized, out RaycastHit hit, delta.magnitude + 0.1f))
                return hit.collider.GetComponentInParent<IrenController>() == player;
            return true;
        }

        public bool Step(IrenController player)
        {
            if (!Alive || player.Health <= 0) return false;
            Vector3 delta = player.transform.position - transform.position;
            bool near = delta.magnitude <= DetectionRadius && Vector3.Distance(home, transform.position) < 16f;
            if (near)
            {
                Vector3 flat = Vector3.ProjectOnPlane(delta, Vector3.up);
                if (flat.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(flat);
                if (CanReach(player))
                {
                    if (Time.time < nextAttack) return false;
                    nextAttack = Time.time + 1.1f;
                    player.Hurt(Damage);
                    return true;
                }
                body.SimpleMove(flat.normalized * 2.3f);
            }
            else
            {
                Vector3 back = Vector3.ProjectOnPlane(home - transform.position, Vector3.up);
                body.SimpleMove(back.magnitude > 0.3f ? back.normalized * 1.8f : Vector3.zero);
            }
            return false;
        }

        public void Hurt(int amount)
        {
            if (!Alive) return;
            Health = Mathf.Max(0, Health - amount);
            if (!Alive) gameObject.SetActive(false);
        }
    }
}
