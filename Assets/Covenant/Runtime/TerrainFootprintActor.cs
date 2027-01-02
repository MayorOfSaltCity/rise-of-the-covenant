using System.Collections.Generic;
using UnityEngine;

namespace Covenant.Runtime
{
    /// <summary>Presentation-only registration bridge; does not depend on population or UMA.</summary>
    [DisallowMultipleComponent]
    public sealed class TerrainFootprintActor : MonoBehaviour
    {
        static readonly HashSet<TerrainFootprintActor> actors = new HashSet<TerrainFootprintActor>();
        public readonly struct ActiveActors
        {
            public HashSet<TerrainFootprintActor>.Enumerator GetEnumerator() => actors.GetEnumerator();
        }
        public static ActiveActors Active => default;
        public static TerrainFootprintActor Player { get; private set; }
        bool isPlayer;
        public bool IsPlayer
        {
            get => isPlayer;
            set
            {
                isPlayer = value;
                if (isActiveAndEnabled && value) Player = this;
                else if (Player == this) Player = null;
            }
        }
        void OnEnable() { actors.Add(this); if (isPlayer) Player = this; }
        void OnDisable() { actors.Remove(this); if (Player == this) Player = null; }
    }
}
