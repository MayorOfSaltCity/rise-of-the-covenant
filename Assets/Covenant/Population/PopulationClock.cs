using Covenant.Integration;
using UnityEngine;

/// <summary>Uses the authoritative clock when present. Standalone review remains frozen until an authoritative clock exists.</summary>
public sealed class PopulationClock : MonoBehaviour, IWorldClock
{
    QuestWorldClock worldClock;
    float reviewHours = 9;
    public bool Authoritative=>worldClock!=null;
    public double WorldSeconds => worldClock!=null?worldClock.WorldSeconds:reviewHours*3600d;
    public void ResumeReviewAt(long hour){reviewHours=hour;}
    public float Hour => worldClock != null ? worldClock.Hour : Mathf.Repeat(reviewHours,24);
    void Start() { worldClock = FindFirstObjectByType<QuestWorldClock>(); }
    void Update() { if (worldClock == null) worldClock = FindFirstObjectByType<QuestWorldClock>(); }
}
