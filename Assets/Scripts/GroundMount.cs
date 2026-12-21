using UnityEngine;

namespace Covenant
{
    public sealed class GroundMount : MonoBehaviour
    {
        public void Follow(IrenController rider)
        {
            transform.SetPositionAndRotation(rider.transform.position, rider.transform.rotation);
        }

        public bool TryPark(IrenController rider)
        {
            // Use a nearby, walkable surface. Do not create a second movement/flight controller.
            foreach (float side in new[] { 1f, -1f })
            {
                Vector3 candidate = rider.transform.position + rider.transform.right * side * 2f;
                if (!Physics.Raycast(candidate + Vector3.up * 0.6f, Vector3.down,
                        out RaycastHit hit, 1.3f)) continue;
                if (Vector3.Angle(hit.normal, Vector3.up) > 35f) continue;
                if (Physics.CheckBox(hit.point + Vector3.up * 0.9f,
                        new Vector3(0.65f, 0.65f, 1f), rider.transform.rotation)) continue;
                transform.SetPositionAndRotation(hit.point, rider.transform.rotation);
                return true;
            }
            return false;
        }
    }
}
