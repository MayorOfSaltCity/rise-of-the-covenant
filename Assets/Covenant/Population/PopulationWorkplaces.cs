using System;
using UnityEngine;

/// <summary>Find an existing world landmark, once at job creation. Workers do not recreate stations.</summary>
public static class PopulationWorkplaces
{
    public static Transform Find(Transform settlement,PopulationOccupation role,Vector3 origin)
    {
        return Find(settlement,origin,PopulationOccupationProfiles.For(role).Stations);
    }
    public static Transform Find(Transform settlement,Vector3 origin,params string[] terms)
    {
        if(settlement==null)return null;
        foreach(var term in terms)
        {
            if(string.IsNullOrEmpty(term))continue;
            Transform best=null;float distance=float.PositiveInfinity;
            foreach(Transform child in settlement)
            {
                if(child.name.IndexOf(term,StringComparison.OrdinalIgnoreCase)<0)continue;
                var d=child.position-origin;d.y=0;
                if(d.sqrMagnitude<distance){best=child;distance=d.sqrMagnitude;}
            }
            if(best!=null)return best;
        }
        return null;
    }
}
