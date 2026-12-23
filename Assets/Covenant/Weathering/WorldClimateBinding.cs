using Covenant.Climate;
using Covenant.Integration;
using UnityEngine;

namespace Covenant.Weathering
{
    internal static class WorldClimateBinding
    {
        public static void Ensure(GameObject root)
        {
            var clock=Object.FindFirstObjectByType<QuestWorldClock>();
            if(clock==null)
            {
                clock=root.AddComponent<QuestWorldClock>();
                // Preserve the historical 09:00 first-world review start; save restores overwrite it.
                clock.AdvanceWorld(9*3600d);
            }
            var climate=Object.FindFirstObjectByType<ClimateDirector>();
            if(climate==null)climate=root.AddComponent<ClimateDirector>();
            climate.EnsureRuntimeBinding(clock);
        }
    }
}
