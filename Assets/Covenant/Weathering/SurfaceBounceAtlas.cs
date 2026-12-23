using UnityEngine;

namespace Covenant.Weathering
{
    /// <summary>Baked spatial transport coefficients, independent of time or light colour.</summary>
    public sealed class SurfaceBounceAtlas : ScriptableObject
    {
        public Texture2D Transfer;
        public Vector2 Origin;
        public float CellSize=6;
        public int Width,Height;
        public bool Valid=>Transfer!=null&&Width>0&&Height>0&&CellSize>0&&Transfer.width==Width&&Transfer.height==Height;
    }
}
