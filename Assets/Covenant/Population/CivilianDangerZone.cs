using System;
using System.Collections.Generic;
using UnityEngine;
using Covenant.Combat;

/// <summary>Quest-authored hazard volume. Moving or resizing its box changes the danger boundary.</summary>
public sealed class CivilianDangerZone : MonoBehaviour
{
    [SerializeField] string zoneId;
    [SerializeField] string questTarget;
    [SerializeField] BoxCollider boundary;
    [SerializeField, Min(0)] float safetyMargin=3;
    [SerializeField, Min(0)] float safeSeconds=5;
    static readonly HashSet<CivilianDangerZone> zones=new HashSet<CivilianDangerZone>();
    public string ZoneId=>zoneId;
    public string QuestTarget=>questTarget;
    public float SafeSeconds=>safeSeconds;
    public static IEnumerable<CivilianDangerZone> ActiveZones=>zones;
    void OnEnable(){zones.Add(this);}
    void OnDisable(){zones.Remove(this);}
    public bool Contains(Vector3 position,float margin=0)
    {
        if(boundary==null||!boundary.enabled||!isActiveAndEnabled)return false;
        var local=boundary.transform.InverseTransformPoint(position)-boundary.center;
        var half=boundary.size*.5f;
        var scale=boundary.transform.lossyScale;
        return Mathf.Abs(local.x)<=half.x+margin/Mathf.Max(.001f,Mathf.Abs(scale.x)) &&
               Mathf.Abs(local.y)<=half.y+margin/Mathf.Max(.001f,Mathf.Abs(scale.y)) &&
               Mathf.Abs(local.z)<=half.z+margin/Mathf.Max(.001f,Mathf.Abs(scale.z));
    }
    public static bool Unsafe(Vector3 position)
    {
        foreach(var zone in zones)if(zone!=null&&zone.Contains(position,zone.safetyMargin))return true;
        return false;
    }
    public static bool TryFindEscape(Vector3 origin,Func<Vector3,Vector3?> reachable,out Vector3 destination)
    {
        destination=origin;
        for(float radius=8;radius<=128;radius*=2)
            for(int i=0;i<16;i++)
            {
                float angle=i*Mathf.PI/8;
                var candidate=origin+new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*radius;
                if(Unsafe(candidate))continue;
                var point=reachable(candidate);
                if(point.HasValue&&!Unsafe(point.Value)){destination=point.Value;return true;}
            }
        return false;
    }
}

/// <summary>Serializable per-resident evidence; callers persist this alongside population state.</summary>
[Serializable]
public sealed class CivilianRescueEvidence
{
    public string ZoneId,QuestTarget;
    public float SafeDuration;
    public bool Completed;
    public bool Observe(CivilianDangerZone zone,Vector3 position,bool assisted,bool alive,bool immediateThreat,float elapsed)
    {
        if(Completed||!alive||zone==null||string.IsNullOrWhiteSpace(zone.ZoneId))return false;
        if(string.IsNullOrEmpty(ZoneId))
        {
            if(!assisted||!zone.Contains(position))return false;
            ZoneId=zone.ZoneId;QuestTarget=zone.QuestTarget;
        }
        if(ZoneId!=zone.ZoneId)return false;
        if(!assisted||immediateThreat||CivilianDangerZone.Unsafe(position)){SafeDuration=0;return false;}
        SafeDuration+=Mathf.Max(0,elapsed);
        if(SafeDuration<zone.SafeSeconds)return false;
        Completed=true;return true;
    }
}
