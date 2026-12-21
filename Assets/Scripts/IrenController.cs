using UnityEngine;

namespace Covenant
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class IrenController : MonoBehaviour
    {
        public float walkSpeed = 4f;
        public float runSpeed = 6f;
        public float jumpHeight = 1.8f;
        public float mountSpeed = 9f;
        public int Health { get; private set; } = 100;
        public GroundMount Mounted { get; private set; }
        public bool Grounded => body.isGrounded;
        private CharacterController body;
        private float verticalSpeed;
        private Camera view;

        public void Setup(Camera camera) { view = camera; body = GetComponent<CharacterController>(); }

        public void Step()
        {
            if (Health <= 0) return;
            Vector2 input = PrototypeInput.Movement();
            Vector3 forward = Vector3.ProjectOnPlane(view.transform.forward, Vector3.up).normalized;
            Vector3 right = Vector3.ProjectOnPlane(view.transform.right, Vector3.up).normalized;
            Vector3 direction = right * input.x + forward * input.y;
            float speed = Mounted != null ? mountSpeed :
                (PrototypeInput.Key(KeyCode.LeftShift) ? runSpeed : walkSpeed);
            if (direction.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.LookRotation(direction);
            const float gravity = -20f;
            if (body.isGrounded && verticalSpeed < 0f) verticalSpeed = -2f;
            // Mounts have no jumping, flight, ascent, or aerial input mode.
            if (Mounted == null && body.isGrounded && PrototypeInput.Key(KeyCode.Space, true))
                verticalSpeed = Mathf.Sqrt(-2f * gravity * jumpHeight);
            verticalSpeed += gravity * Time.deltaTime;
            CollisionFlags flags = body.Move((direction * speed + Vector3.up * verticalSpeed) * Time.deltaTime);
            if ((flags & CollisionFlags.Above) != 0 && verticalSpeed > 0f) verticalSpeed = 0f;
            if (Mounted != null) Mounted.Follow(this);
        }

        public bool ToggleMount(GroundMount mount)
        {
            if (Health <= 0 || !Grounded) return false;
            if (Mounted != null)
            {
                if (!Mounted.TryPark(this)) return false;
                Mounted = null;
                return true;
            }
            if (mount == null || Vector3.Distance(transform.position, mount.transform.position) > 3f)
                return false;
            Mounted = mount;
            mount.Follow(this);
            return true;
        }

        public void Hurt(int damage) { Health = Mathf.Max(0, Health - damage); }
    }
}
