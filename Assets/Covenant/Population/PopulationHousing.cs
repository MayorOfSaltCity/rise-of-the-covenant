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
    [Serializable] public sealed class Residence
    {public string Resident,Settlement,Building;public int Sibling,Bed;}

    public Residence[] Capture()
    {
        Refresh(); // also release buildings removed by world construction since the last roster revision
        return assigned.OrderBy(p=>p.Key,StringComparer.Ordinal).Select(p=>new Residence
        {
            Resident=p.Key,Settlement=roster.SheetOf(p.Key).Settlement,
            Building=p.Value.home.name,Sibling=p.Value.home.transform.GetSiblingIndex(),Bed=p.Value.bed
        }).ToArray();
    }

    public void Restore(Residence[] saved)
    {
        assigned.Clear();revision=-1;
        if(world!=null&&saved!=null)
        foreach(var r in saved)
        {
            if(r==null||string.IsNullOrEmpty(r.Resident)||string.IsNullOrEmpty(r.Settlement)||assigned.ContainsKey(r.Resident))continue;
            var sheet=roster.SheetOf(r.Resident);
            if(sheet==null||roster.IsDead(r.Resident)||sheet.Settlement!=r.Settlement)continue;
            var site=world.Find(r.Settlement);
            if(site==null||r.Sibling<0||r.Sibling>=site.childCount)continue;
            var building=BuildingInterior.On(site.GetChild(r.Sibling));
            if(building==null||building.name!=r.Building||building.Kind!=BuildingInterior.Use.Residence||
                r.Bed<0||r.Bed>=building.BedCount||assigned.Values.Contains((building,r.Bed)))continue;
            assigned.Add(r.Resident,(building,r.Bed));
        }
        Refresh();
    }

    public PopulationHousing(PopulationRoster roster,Transform world,IEnumerable<PopulationMember> members)
    {
        this.roster=roster;this.world=world;
        origins=members.ToDictionary(m=>m.StableId,m=>m.transform.position,StringComparer.Ordinal);
    }

    public bool TryHome(string id,out BuildingInterior home,out int bed)
    {
        if(revision!=roster.Revision||(assigned.TryGetValue(id,out var existing)&&existing.home==null))Refresh();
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
                string.IsNullOrEmpty(sheet.Settlement)||world.Find(sheet.Settlement)!=building.transform.parent)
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
