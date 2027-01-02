using UnityEngine;

namespace Covenant.Runtime
{
    /// <summary>Shared world-height sampling for authored spawn and camera anchors.</summary>
    public static class TerrainGrounding
    {
        public static bool TryHeight(Vector3 point, out float height)
        {
            foreach (var terrain in Terrain.activeTerrains)
            {
                if (!terrain || !terrain.terrainData) continue;
                var origin = terrain.transform.position; var size = terrain.terrainData.size;
                if (point.x < origin.x || point.z < origin.z || point.x > origin.x + size.x || point.z > origin.z + size.z) continue;
                height = terrain.SampleHeight(point) + origin.y; return true;
            }
            height = 0; return false;
        }

        public static Vector3 AboveGround(Vector3 point, float clearance)
        {
            if (TryHeight(point, out float height)) point.y = Mathf.Max(point.y, height + clearance);
            return point;
        }

        public static void PlaceActor(Transform actor, Vector3 point, Quaternion rotation)
        {
            var motor = actor.GetComponent<CharacterController>();
            float bottom = motor ? (motor.center.y - motor.height * .5f) * Mathf.Abs(actor.lossyScale.y) : 0;
            if (TryHeight(point, out float height)) point.y = Mathf.Max(point.y, height + .12f - bottom);
            bool enabled = motor && motor.enabled;
            if (enabled) motor.enabled = false;
            actor.SetPositionAndRotation(point, rotation);
            if (enabled) motor.enabled = true;
        }
    }
}
