using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>Capacity-aware housing allocation for the durable roster, not streamed bodies.
/// Authored named homes have priority; ordinary residents fill available local beds.
/// No NPC is given a bed outside their settlement or a bed already occupied by another resident.</summary>
public sealed class PopulationHousing
{
    readonly PopulationRoster roster;
    readonly Transform world;
    readonly Dictionary<string,Vector3> origins;
    readonly Dictionary<string,(BuildingInterior home,int bed)> assigned=new(StringComparer.Ordinal);
    int revision=-1;

    public PopulationHousing(PopulationRoster roster,Transform world,IEnumerable<PopulationMember> members)
    {
        this.roster=roster;this.world=world;
        origins=members.ToDictionary(m=>m.StableId,m=>m.transform.position,StringComparer.Ordinal);
    }

    public bool TryHome(string id,out BuildingInterior home,out int bed)
    {
        if(revision!=roster.Revision)Refresh();
        if(assigned.TryGetValue(id,out var assignment)&&assignment.home!=null)
        {home=assignment.home;bed=assignment.bed;return true;}
        home=null;bed=-1;return false;
    }

    void Refresh()
    {
        revision=roster.Revision;
        // Retain existing valid assignments on job changes; release dead or relocated residents.
        foreach(var pair in assigned.ToArray())
        {
            var sheet=roster.SheetOf(pair.Key);
            var building=pair.Value.home;
            if(sheet==null||roster.IsDead(pair.Key)||building==null||world==null||
                world.Find(sheet.Settlement??"")!=building.transform.parent)
                assigned.Remove(pair.Key);
        }
        if(world==null)return;
        foreach(var group in roster.Sheets.Where(s=>s.StableId!="CH001"&&!roster.IsDead(s.StableId)&&!string.IsNullOrEmpty(s.Settlement))
            .GroupBy(s=>s.Settlement))
        {
            var site=world.Find(group.Key);if(site==null)continue;
            var homes=site.Cast<Transform>().Select(BuildingInterior.On)
                .Where(b=>b!=null&&b.Kind==BuildingInterior.Use.Residence&&b.BedCount>0).ToArray();
            var free=homes.SelectMany(b=>Enumerable.Range(0,b.BedCount).Select(i=>(home:b,bed:i)))
                .Where(slot=>!assigned.Values.Contains(slot)).ToList();
            foreach(var resident in group.OrderByDescending(s=>s.StoryProtected).ThenBy(s=>s.StableId,StringComparer.Ordinal))
            {
                if(assigned.ContainsKey(resident.StableId))continue;
                var origin=resident.Settlement==resident.AuthoredSettlement&&origins.TryGetValue(resident.StableId,out var p)?p:site.position;
                var candidates=free.Where(s=>!resident.StoryProtected||
                    (resident.Settlement==resident.AuthoredSettlement&&!string.IsNullOrEmpty(resident.HomeLandmark)&&
                     s.home.name.Equals(resident.HomeLandmark,StringComparison.OrdinalIgnoreCase)));
                var slot=candidates.OrderByDescending(s=>resident.Settlement==resident.AuthoredSettlement&&
                    s.home.name.Equals(resident.HomeLandmark,StringComparison.OrdinalIgnoreCase))
                    .ThenBy(s=>(s.home.transform.position-origin).sqrMagnitude).ThenBy(s=>s.home.transform.GetSiblingIndex()).ThenBy(s=>s.bed)
                    .FirstOrDefault();
                if(slot.home==null)continue;
                assigned.Add(resident.StableId,slot);free.Remove(slot);
            }
        }
    }
}
