using UnityEngine;
namespace Covenant.Weathering
{
    // Retain the type only so previously saved scenes do not acquire missing-script references.
    // The former screen-space distance tint and radial post effect are deliberately retired.
    [RequireComponent(typeof(Camera))]
    public sealed class SolarDiffusion : MonoBehaviour
    {
        public Light Sun;
        public float Daylight, Density;
        void OnEnable() { enabled=false; }
    }
}
