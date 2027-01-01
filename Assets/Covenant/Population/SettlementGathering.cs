using System;
using System.Collections.Generic;
using System.Linq;
using Covenant.Industry;
using UnityEngine;

/// <summary>Finite gathering trips and public-house service, using the same resident and stock ledgers.</summary>
public sealed partial class SettlementIndustry
{
    [Serializable] public sealed class HuntTask
    {
        public string Hunter,Town,Target;
        public int CarriedFood;
        public long StartedHour,LastStrikeStep=-1;
    }

    readonly Dictionary<string,HuntTask> hunts=new(StringComparer.Ordinal);
    readonly Dictionary<string,Transform> taprooms=new(StringComparer.Ordinal);

    bool CanHunt(PopulationCharacterSheet sheet)
    {
        var occupation=roster.OccupationOf(sheet.StableId);
        return !sheet.StoryProtected&&!roster.IsServing(sheet.StableId)&&
            (occupation==PopulationOccupation.None||occupation==PopulationOccupation.Scout||
             occupation==PopulationOccupation.Farmer||occupation==PopulationOccupation.Fisher);
    }

    int ResidentReserve(string town)=>Math.Min(800,roster.Sheets.Count(s=>s.Settlement==town&&!roster.IsDead(s.StableId)&&!IsMigrating(s.StableId))*2);

    void StartHunts()
    {
        if(Wildlife==null)return;
        var reserved=new HashSet<string>(hunts.Values.Where(h=>h.CarriedFood==0&&!string.IsNullOrEmpty(h.Target)).Select(h=>h.Target),StringComparer.Ordinal);
        foreach(var town in towns.Values.OrderBy(t=>t.Id,StringComparer.Ordinal))
        {
            if(hunts.Values.Any(h=>h.Town==town.Id)||town.Store.Get(Good.Food)+town.Store.Get(Good.Fish)>=ResidentReserve(town.Id))continue;
            if(SupplyAnchor(town.Id,false)==null)continue;
            var hunter=roster.Sheets.Where(s=>s.Settlement==town.Id&&CanHunt(s)&&Available(s.StableId))
                .OrderBy(s=>roster.OccupationOf(s.StableId)==PopulationOccupation.None?0:1)
                .ThenBy(s=>s.StableId,StringComparer.Ordinal).FirstOrDefault();
            if(hunter==null)continue;
            string prey=Wildlife.FindHuntTarget(Centre(town.Id),reserved,350);
            if(prey==null)continue;
            hunts.Add(hunter.StableId,new HuntTask{Hunter=hunter.StableId,Town=town.Id,Target=prey,StartedHour=hour});
            reserved.Add(prey);used.Add(hunter.StableId);
        }
    }

    public bool IsHunting(string id)=>hunts.ContainsKey(id);
    public bool HasAssignedWork(string id)=>WorkHour(hour)&&Duty(id)&&(hunts.ContainsKey(id)||assignments.ContainsKey(id)||IsCarrier(id));
    public bool IsGatheringWork(string id)=>IsHunting(id)||assignments.TryGetValue(id,out var station)&&
        (station.Id.EndsWith(":grain",StringComparison.Ordinal)||station.Id.EndsWith(":fiber",StringComparison.Ordinal)||
         station.Id.EndsWith(":water",StringComparison.Ordinal)||station.Id.EndsWith(":honey",StringComparison.Ordinal)||
         station.Id.EndsWith(":mead",StringComparison.Ordinal));

    bool TryHuntDestination(string id,out Vector3 point,out Vector3 target)
    {
        point=target=default;
        if(!hunts.TryGetValue(id,out var hunt)||!Duty(id)||!WorkHour(hour))return false;
        if(hunt.CarriedFood==0)
        {
            if(Wildlife==null||!Wildlife.TryHuntPosition(hunt.Target,out target))return false;
            point=target;
            // The visible resident may only have a camera-local navigation tile. Walk the next leg
            // toward distant prey; the offscreen resident continues towards the actual target.
            var body=bodies[id];
            if(body.IsPresented&&HorizontalDistance(body.transform.position,target)>30)
            {
                var direction=target-body.transform.position;direction.y=0;
                point=navigation.PresentationPosition(body.transform.position+direction.normalized*25);
            }
            return true;
        }
        var anchor=SupplyAnchor(hunt.Town,false);
        if(anchor==null)return false;
        target=anchor.position;point=Approach(anchor,bodies[id].transform.position);return true;
    }

    // Called with actual world time, after streamed-out residents have advanced their logical positions.
    // Work pauses during survival, sleep, socialising and fighting. No stock arrives before the return journey.
    public void AdvanceHunts(double worldSeconds)
    {
        if(Wildlife==null||hour<0)return;
        long step=(long)(worldSeconds/60d);
        foreach(var hunt in hunts.Values.ToArray())
        {
            if(roster.IsDead(hunt.Hunter)||roster.SheetOf(hunt.Hunter)?.Settlement!=hunt.Town)
            {hunts.Remove(hunt.Hunter);continue;}
            if(hunt.CarriedFood==0&&(!Wildlife.TryHuntPosition(hunt.Target,out var prey)||
                HorizontalDistance(prey,Centre(hunt.Town))>350||hour-hunt.StartedHour>24))
            {hunts.Remove(hunt.Hunter);continue;}
            if(!Duty(hunt.Hunter)||!WorkHour(hour)||!TryHuntDestination(hunt.Hunter,out var point,out _))continue;
            var body=bodies[hunt.Hunter];
            if(Condition(hunt.Hunter)?.Conscious!=true)continue;
            if(hunt.CarriedFood>0)
            {
                if(HorizontalDistance(body.transform.position,point)>4)continue;
                var stock=towns[hunt.Town].Store;
                int delivered=Math.Min(hunt.CarriedFood,Stock.Capacity-stock.Total);
                if(delivered>0&&stock.Add(Good.Food,delivered))
                {
                    hunt.CarriedFood-=delivered;PayWork(hunt.Hunter,hunt.Town);
                    if(hunt.CarriedFood==0)hunts.Remove(hunt.Hunter);
                }
                continue;
            }
            if(step<=hunt.LastStrikeStep)continue;
            if(Wildlife.TryHuntStrike(hunt.Target,body.transform,body.IsPresented,out var meat))
            {
                hunt.LastStrikeStep=step;
                if(meat>0){hunt.CarriedFood=meat;hunt.Target=null;}
            }
        }
    }

    void ValidateHunts(HuntTask[] saved,Func<string,string> residence,HashSet<string> carriers)
    {
        var people=new HashSet<string>(StringComparer.Ordinal);var prey=new HashSet<string>(StringComparer.Ordinal);
        foreach(var h in saved??Array.Empty<HuntTask>())
        {
            if(h==null||h.Hunter==null||h.Town==null||!bodies.ContainsKey(h.Hunter)||!sites.ContainsKey(h.Town)||
                (residence==null?roster.SheetOf(h.Hunter)?.Settlement:residence(h.Hunter))!=h.Town||
                !people.Add(h.Hunter)||carriers.Contains(h.Hunter)||h.CarriedFood<0||h.CarriedFood>10||
                h.StartedHour<0||h.LastStrikeStep< -1||
                (h.CarriedFood==0?(string.IsNullOrEmpty(h.Target)||!prey.Add(h.Target)):!string.IsNullOrEmpty(h.Target)))
                throw new ArgumentException("Invalid hunting trip");
        }
    }

    Transform Taproom(Transform site)
    {
        // An authored public house wins. Older settlements do not contain dedicated inns,
        // so an existing market stall temporarily provides the public-house service.
        var actual=site.Cast<Transform>().FirstOrDefault(t=>string.Equals(t.name,"Inn",StringComparison.OrdinalIgnoreCase)||
            string.Equals(t.name,"Pub",StringComparison.OrdinalIgnoreCase)||
            t.name.IndexOf("tavern",StringComparison.OrdinalIgnoreCase)>=0||
            t.name.IndexOf("public house",StringComparison.OrdinalIgnoreCase)>=0||
            t.name.IndexOf(" inn",StringComparison.OrdinalIgnoreCase)>=0||
            t.name.IndexOf("inn ",StringComparison.OrdinalIgnoreCase)>=0||
            t.name.IndexOf("alehouse",StringComparison.OrdinalIgnoreCase)>=0);
        return actual??PopulationWorkplaces.Find(site,site.position,"marketstall","market stall","market");
    }

    public bool TryTaproomPoint(string id,out Vector3 point)
    {
        point=default;
        var sheet=roster.SheetOf(id);
        if(sheet==null||string.IsNullOrEmpty(sheet.Settlement)||!taprooms.TryGetValue(sheet.Settlement,out var anchor))return false;
        var interior=BuildingInterior.On(anchor);
        return interior!=null&&interior.TryPoint(BuildingInterior.Activity.Customer,id,out point);
    }

    bool AtTaproom(string id,Transform anchor)
    {
        if(TryTaproomPoint(id,out var customer))
            return Vector3.Distance(bodies[id].transform.position,customer)<=1.6f;
        return HorizontalDistance(bodies[id].transform.position,Approach(anchor,bodies[id].transform.position))<=5;
    }

    void ServeMead()
    {
        // Optional social consumption, never a substitute for water or food survival supplies.
        if(hour%24<18||hour%24>=21)return;
        foreach(var pair in taprooms)
        {
            var town=towns[pair.Key];
            if(town.Store.Get(Good.Mead)<=0)continue;
            var resident=roster.Sheets.Where(s=>s.Settlement==town.Id&&!roster.IsDead(s.StableId)&&!IsAway(s.StableId)&&!IsHunting(s.StableId))
                .FirstOrDefault(s=>survival.TryGetValue(s.StableId,out var a)&&a.Gold>=2&&a.LastMeadDay<hour/24&&
                    Condition(s.StableId)?.Conscious==true&&Condition(s.StableId).Hunger<60&&Condition(s.StableId).Thirst<60&&
                    (will.Get(s.StableId)?.Action==FreeWillController.Intent.Duty||will.Get(s.StableId)?.Action==FreeWillController.Intent.Socialise)&&
                    AtTaproom(s.StableId,pair.Value));
            if(resident==null||town.MarketGold>long.MaxValue-2||!town.Store.Take(Good.Mead,1))continue;
            var account=survival[resident.StableId];account.Gold-=2;town.MarketGold+=2;
            account.LastMeadDay=hour/24;town.MeadServed++;
        }
    }
}
