using UnityEngine;

namespace Covenant.Characters
{
    public sealed class DesktopReviewFlyCamera : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            var camera = Camera.main;
            if (camera != null && camera.GetComponent<DesktopReviewFlyCamera>() == null)
                camera.gameObject.AddComponent<DesktopReviewFlyCamera>();
        }

        float yaw;
        float pitch;

        void OnEnable()
        {
            var angles = transform.eulerAngles;
            yaw = angles.y;
            pitch = angles.x;
        }

        void Update()
        {
            if (Input.GetMouseButton(1))
            {
                yaw += Input.GetAxis("Mouse X") * 3f;
                pitch -= Input.GetAxis("Mouse Y") * 3f;
                pitch = Mathf.Clamp(pitch, -89f, 89f);
                transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
            }

            float speed = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) ? 30f : 8f;
            float horizontal = (Input.GetKey(KeyCode.D) ? 1f : 0f) - (Input.GetKey(KeyCode.A) ? 1f : 0f);
            float forward = (Input.GetKey(KeyCode.W) ? 1f : 0f) - (Input.GetKey(KeyCode.S) ? 1f : 0f);
            float vertical = (Input.GetKey(KeyCode.E) ? 1f : 0f) - (Input.GetKey(KeyCode.Q) ? 1f : 0f);

            Vector3 movement = transform.right * horizontal + transform.forward * forward + Vector3.up * vertical;
            transform.position += movement.normalized * speed * Time.deltaTime;
        }
    }
}
