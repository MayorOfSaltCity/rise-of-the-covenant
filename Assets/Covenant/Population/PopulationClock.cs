using Covenant.Integration;
using UnityEngine;

/// <summary>Uses the authoritative clock when present. Standalone world review starts in the working day.</summary>
public sealed class PopulationClock : MonoBehaviour, IWorldClock
{
    QuestWorldClock worldClock;
    float reviewHours = 9;
    public float Hour => worldClock != null ? worldClock.Hour : Mathf.Repeat(reviewHours,24);
    void Start() { worldClock = FindFirstObjectByType<QuestWorldClock>(); }
    void Update() { if (worldClock == null) reviewHours += Time.deltaTime / 60f; }
}
