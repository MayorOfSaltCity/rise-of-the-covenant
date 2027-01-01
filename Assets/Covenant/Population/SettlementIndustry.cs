using System;
using System.Collections.Generic;
using System.Linq;
using Covenant.Industry;
using Covenant.Construction;
using UnityEngine;

/// <summary>Settlement-owned industry, independent of camera visibility and player progress.
    /// Links are copied from the authored trade roads, not generated from geographic proximity.</summary>
public sealed partial class SettlementIndustry
{
    [Serializable] public sealed class Town
    {
        public string Id;public Stock Store=new Stock(); public long MarketGold=100;
        public long FoodShortfall,WaterShortfall,SlagDisposed,MeadServed; public long LastRationDay=-1;
    }
    [Serializable] public sealed class Experience
    {public string Resident;public RecipeId Recipe;public int Hours;}
    [Serializable] public sealed class Snapshot
    {
        public long Hour=-1,NextCargo;
        public Town[] Towns=Array.Empty<Town>();public Facility[] Facilities=Array.Empty<Facility>();
        public HearthspireFabric.State Fabric;
        public Cargo[] Cargo=Array.Empty<Cargo>();public Experience[] Skills=Array.Empty<Experience>();public SurvivalAccount[] Survival;public WildlifeSimulation.Snapshot Wildlife;public HuntTask[] Hunts;
    }
    sealed class Station
    {
        public string Id,Town;public Transform Anchor;public RecipeId[] Recipes;
        public int Deposit,RenewalDays;public Transform[] Trees=Array.Empty<Transform>();
        public PopulationOccupation[] Roles;
    }
    readonly PopulationRoster roster;
    readonly FreeWillController will;
    readonly SettlementConstruction construction;
    readonly PopulationNavigation navigation;
    readonly Dictionary<string,PopulationMember> bodies;
    readonly Dictionary<string,Transform> sites=new(StringComparer.Ordinal);
    readonly Dictionary<string,Station> stations=new(StringComparer.Ordinal);
    readonly Dictionary<string,Town> towns=new(StringComparer.Ordinal);
    readonly Dictionary<string,Facility> facilities=new(StringComparer.Ordinal);
    readonly Dictionary<string,HashSet<string>> roads=new(StringComparer.Ordinal);
    readonly List<Cargo> cargo=new();
    readonly Dictionary<(string,RecipeId),Experience> skills=new();
    readonly Dictionary<string,Station> assignments=new(StringComparer.Ordinal);
    readonly HashSet<string> used=new(StringComparer.Ordinal);
    readonly Dictionary<(string,Good),int> requests=new();
    readonly Dictionary<string,RecipeId> goals=new(StringComparer.Ordinal);
    long hour=-1,nextCargo;
    public HearthspireFabric Fabric {get;private set;}
    public WildlifeSimulation Wildlife {get;private set;}

    public SettlementIndustry(PopulationRoster roster,FreeWillController will,SettlementConstruction construction,PopulationNavigation navigation,Transform world,PopulationMember[] members)
    {
        this.roster=roster;this.will=will;this.construction=construction;this.navigation=navigation;
        bodies=members.ToDictionary(m=>m.Sheet.StableId,StringComparer.Ordinal);
        if(world==null)return;
        foreach(Transform civ in world)
            if(civ.name.StartsWith("C0",StringComparison.Ordinal)&&!civ.name.StartsWith("C06",StringComparison.Ordinal))
                foreach(Transform site in civ)
                {
                    string id=civ.name+"/"+site.name;
                    sites.Add(id,site);roads.Add(id,new HashSet<string>(StringComparer.Ordinal));
                    Discover(id,site);
                    if(site.name=="Hearthspire (Ember city)")Fabric=new HearthspireFabric(id,site,navigation);
                }
        // Authored road connectivity in CovenantWorldAssembly. No ocean crossings or invented links.
        Link("Hearthspire (Ember city)","Mining village");Link("Hearthspire (Ember city)","Forge town");
        Link("Hearthspire (Ember city)","River border refuge");Link("River border refuge","Confluence council town");
        Link("Forge town","Border sanctuary");Link("Border sanctuary","Free Hearth crossroads");
        Link("Confluence council town","Free Hearth crossroads");Link("Free Hearth crossroads","Western harbour");
        Link("Confluence council town","Levee village");Link("Levee village","Estuary market");
        Link("River border refuge","Millford village");Link("Millford village","Levee village");
        Link("Free Hearth crossroads","Fishing village");Link("Hearthspire (Ember city)","Waterfall monastery");
        Link("Eastern harbour","Celestial capital");Link("Celestial capital","Border court town");
        Link("Border court town","Cliff refuge");Link("Border court town","Eastern fishing village");
        Wildlife=new WildlifeSimulation(navigation.transform,world,stations.Values
            .Where(s=>s.Id.EndsWith(":grain",StringComparison.Ordinal))
            .ToDictionary(s=>s.Town,s=>s.Anchor,StringComparer.Ordinal),
            sites.Keys.ToDictionary(id=>id,id=>Centre(id),StringComparer.Ordinal));
        Reset();
    }
    void Link(string a,string b)
    {
        var first=sites.Keys.SingleOrDefault(x=>x.EndsWith("/"+a,StringComparison.Ordinal));
        var second=sites.Keys.SingleOrDefault(x=>x.EndsWith("/"+b,StringComparison.Ordinal));
        if(first==null||second==null)return;
        roads[first].Add(second);roads[second].Add(first);
    }
    void Add(string town,string suffix,Transform anchor,int deposit,RecipeId[] recipes,PopulationOccupation[] roles,Transform[] trees=null,int renewalDays=0)
    {
        if(anchor==null)return;
        string id=town+":"+suffix;
        stations.Add(id,new Station{Id=id,Town=town,Anchor=anchor,Deposit=deposit,RenewalDays=renewalDays,Recipes=recipes,Roles=roles,Trees=trees??Array.Empty<Transform>()});
    }
    void Discover(string town,Transform site)
    {
        Transform Find(params string[] terms)=>PopulationWorkplaces.Find(site,site.position,terms);
        var mine=Find("mine head");
        Add(town,"stone",mine,30000,new[]{RecipeId.Quarry},new[]{PopulationOccupation.Miner});
        Add(town,"ore",mine,6000,new[]{RecipeId.Mine},new[]{PopulationOccupation.Miner});
        var miners=new[]{PopulationOccupation.Miner};
        Add(town,"marble",mine,288,new[]{RecipeId.QuarryMarble},miners);
        Add(town,"slate",mine,8016,new[]{RecipeId.QuarrySlate},miners);
        Add(town,"copper",mine,336,new[]{RecipeId.Copper},miners);
        Add(town,"tin",mine,84,new[]{RecipeId.Tin},miners);
        Add(town,"gold",mine,16,new[]{RecipeId.Gold},miners);
        Add(town,"sand",mine,3216,new[]{RecipeId.Sand},miners);
        Add(town,"clay",mine,Math.Max(4096,72),new[]{RecipeId.Clay},miners);
        var forge=Find("forge stall","forgestall","communal furnace","great furnace","forge");
        Add(town,"forge",forge,0,new[]{RecipeId.Smelt,RecipeId.Charcoal,RecipeId.Tiles},
            new[]{PopulationOccupation.Smith,PopulationOccupation.Engineer});
        // An existing trade site hosts a small woodworking/masonry bench, not a newly invented settlement.
        var bench=forge!=null?forge:Find("workshop","repair","water mill","warehouse","marketstall","market stall","barn");
        Add(town,"bench",bench,0,new[]{RecipeId.Saw,RecipeId.Masonry,RecipeId.Shingles,RecipeId.Charcoal},
            new[]{PopulationOccupation.Repairer,PopulationOccupation.Smith,PopulationOccupation.Engineer,PopulationOccupation.DockWorker});
        var artisans=new[]{PopulationOccupation.Repairer,PopulationOccupation.Smith,PopulationOccupation.Engineer,PopulationOccupation.DockWorker};
        var smiths=new[]{PopulationOccupation.Smith,PopulationOccupation.Engineer,PopulationOccupation.Repairer};
        // Separate production lanes at authored workyards avoid a circular fuel/forge order.
        foreach(var recipe in new[]{RecipeId.Saw,RecipeId.Masonry,RecipeId.CutMarble,RecipeId.CutSlate,RecipeId.Mortar,RecipeId.Weave,RecipeId.Charcoal})
            Add(town,"craft-"+recipe,bench,0,new[]{recipe},artisans);
        foreach(var recipe in new[]{RecipeId.CastBronze,RecipeId.Gilding,RecipeId.Glass,RecipeId.Brick,RecipeId.FiredTile,RecipeId.Smelt})
            Add(town,"kiln-"+recipe,forge,0,new[]{recipe},smiths);
        var fields=Find("field","farm","barn");var well=Find("well","water mill","watermill","pier","dock");
        var farmers=new[]{PopulationOccupation.Farmer,PopulationOccupation.Repairer,PopulationOccupation.DockWorker,PopulationOccupation.None};
        Add(town,"grain",fields,4800,new[]{RecipeId.HarvestGrain},farmers,null,90);
        Add(town,"fiber",fields,512,new[]{RecipeId.HarvestFiber},farmers,null,90);
        Add(town,"water",well,4096,new[]{RecipeId.DrawWater},farmers.Concat(artisans).Distinct().ToArray(),null,1);
        Add(town,"fishing",Find("pier","dock","harbour"),480,new[]{RecipeId.Fish},new[]{PopulationOccupation.Fisher,PopulationOccupation.DockWorker,PopulationOccupation.None},null,1);
        // The field is the provisional apiary landmark; honey is a finite renewable deposit.
        Add(town,"honey",fields,96,new[]{RecipeId.HarvestHoney},farmers,null,3);
        var taproom=Taproom(site);
        if(taproom!=null)
        {
            taprooms.Add(town,taproom);
            Add(town,"mead",taproom,0,new[]{RecipeId.BrewMead},new[]{PopulationOccupation.Merchant,PopulationOccupation.Farmer,PopulationOccupation.None});
        }
        var kitchen=BuildingInterior.On(taproom)?.Kind==BuildingInterior.Use.Inn?taproom:bench??fields??well;
        Add(town,"kitchen",kitchen,0,new[]{RecipeId.Bake},farmers.Concat(artisans).Distinct().ToArray());
        // Every actual city forge has independent production capacity.
        foreach(Transform item in site)
            if(item!=forge&&item.name.StartsWith("ForgeStall",StringComparison.Ordinal))
                Add(town,"forge-"+item.GetSiblingIndex(),item,0,new[]{RecipeId.CastBronze,RecipeId.Gilding,RecipeId.Glass,RecipeId.Smelt,RecipeId.Brick,RecipeId.FiredTile},smiths);
        var treesRoot=site.Find("Settlement dressing (generated)/Trees");
        if(treesRoot!=null&&treesRoot.childCount>0)
        {
            var trees=treesRoot.Cast<Transform>().ToArray();
            Add(town,"woodlot",trees[0],trees.Length*6,new[]{RecipeId.FellTree},
                new[]{PopulationOccupation.Farmer,PopulationOccupation.Repairer,PopulationOccupation.Smith,PopulationOccupation.DockWorker},trees,365);
        }
    }
    void Reset()
    {
        hour=-1;nextCargo=0;Fabric?.Reset();towns.Clear();facilities.Clear();cargo.Clear();skills.Clear();assignments.Clear();used.Clear();requests.Clear();goals.Clear();hunts.Clear();
        foreach(var id in sites.Keys)
        {
            var town=new Town{Id=id};towns.Add(id,town);
            // Explicit finite opening raw inventories. No manufactured construction goods or recurring freebies.
            if(stations.ContainsKey(id+":bench"))town.Store.Add(Good.Logs,60);
            if(stations.ContainsKey(id+":forge")){town.Store.Add(Good.Clay,48);town.Store.Add(Good.Charcoal,24);}
            int residents=roster.Sheets.Count(s=>s.Settlement==id&&!roster.IsDead(s.StableId));
            int reserve=Math.Min(800,residents*2);if(reserve>0){town.Store.Add(Good.Food,reserve);town.Store.Add(Good.Water,reserve);}
        }
        ResetSurvival();
        Wildlife?.Reset();
        foreach(var station in stations.Values)
            facilities.Add(station.Id,new Facility{Id=station.Id,Town=station.Town,Deposit=station.Deposit,
                InitialDeposit=station.Deposit,Allowed=(RecipeId[])station.Recipes.Clone()});
    }
    static bool WorkHour(long h)=>h%24>=7&&h%24<10||h%24>=11&&h%24<13||h%24>=14&&h%24<18;
    bool Duty(string id)=>!roster.IsDead(id)&&will.Get(id)?.Action==FreeWillController.Intent.Duty;
    bool CarrierRole(PopulationOccupation role)=>role==PopulationOccupation.Merchant||role==PopulationOccupation.Courier||
        role==PopulationOccupation.DockWorker||role==PopulationOccupation.Miner||role==PopulationOccupation.Smith||
        role==PopulationOccupation.Repairer||role==PopulationOccupation.Farmer||role==PopulationOccupation.Engineer;
    bool Available(string id)=>Duty(id)&&!used.Contains(id)&&!IsCarrier(id)&&!IsHunting(id)&&!construction.CanWork(id);
    public string TravelObjective(string id)
    {
        var trip=cargo.FirstOrDefault(c=>c.Carrier==id);
        return trip==null?null:trip.Returning?trip.Origin:trip.Destination;
    }
    public bool IsCarrier(string id)=>cargo.Any(c=>c.Carrier==id);
    public bool IsAway(string id)=>cargo.Any(c=>c.Carrier==id&&c.Departed)||IsMigrating(id);
    public bool TryGetDeparture(string id,out Vector3 point)
    {
        point=default;var trip=cargo.FirstOrDefault(c=>c.Carrier==id&&!c.Departed);
        if(trip==null)return false;
        var site=sites[trip.Origin];
        var anchor=PopulationWorkplaces.Find(site,Centre(trip.Origin),"city gates","warehouse","marketstall","market stall","mine head","forge","barn","well");
        if(anchor==null)return false;
        Vector3 dir=Centre(trip.Route[1])-anchor.position;dir.y=0;
        if(dir.sqrMagnitude<.01f)dir=Vector3.forward;
        float radius=5;var rs=anchor.GetComponentsInChildren<Renderer>();
        if(rs.Length>0){var b=rs[0].bounds;foreach(var r in rs)b.Encapsulate(r.bounds);radius=Mathf.Clamp(Mathf.Max(b.extents.x,b.extents.z)+2,4,18);}
        point=anchor.position+dir.normalized*radius;return true;
    }
    public bool BusyThisHour(string id)=>used.Contains(id)||IsCarrier(id)||IsHunting(id)||SurvivalActivity(id)!=SurvivalAction.None;
    bool TryBuildingWorkPoint(string id,Station station,out Vector3 point)
    {
        point=default;
        // Tree cutting and other resource nodes are exterior jobs, not shop counters.
        if(station==null||station.Trees.Length>0)return false;
        var interior=BuildingInterior.On(Anchor(station));
        if(interior==null)return false;
        int slot=interior.Kind==BuildingInterior.Use.Inn?
            (station.Id.EndsWith(":mead",StringComparison.Ordinal)?0:station.Id.EndsWith(":kitchen",StringComparison.Ordinal)?1:-1):-1;
        return interior.TryPoint(BuildingInterior.Activity.Work,id,out point,slot);
    }
    public bool UsesBuildingWorkPoint(string id)=>assignments.TryGetValue(id,out var station)&&TryBuildingWorkPoint(id,station,out _);
    public bool TryGetWorksite(string id,out Vector3 point,out Vector3 target)
    {
        point=target=default;
        if(IsHunting(id))return TryHuntDestination(id,out point,out target);
        if(!assignments.TryGetValue(id,out var station)||!Duty(id)||IsCarrier(id))return false;
        var anchor=Anchor(station);if(anchor==null)return false;
        target=anchor.position;
        if(TryBuildingWorkPoint(id,station,out point))return true;
        Vector3 direction=bodies[id].transform.position-target;direction.y=0;
        if(direction.sqrMagnitude<.01f)direction=Vector3.forward;
        var rs=anchor.GetComponentsInChildren<Renderer>();
        float radius=station.Trees.Length>0?2.4f:4f;
        if(station.Trees.Length==0&&rs.Length>0)
        {
            var bounds=rs[0].bounds;foreach(var r in rs)bounds.Encapsulate(r.bounds);
            radius=Mathf.Clamp(Mathf.Max(bounds.extents.x,bounds.extents.z)+1.5f,3,18);
        }
        // Stable direction per worker, independent of frame timing.
        uint hash=2166136261;unchecked{foreach(char c in id)hash=(hash^c)*16777619;}
        float a=(hash%360)*Mathf.Deg2Rad;
        point=target+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*radius;
        return true;
    }
    Transform Anchor(Station station)
    {
        if(station.Trees.Length==0)return station.Anchor;
        var facility=facilities[station.Id];int harvested=(facility.InitialDeposit-facility.Deposit)/6;
        // During a reserved logging order the last reserved tree is still the current worksite.
        if(facility.Active)harvested--;
        return station.Trees[Mathf.Clamp(harvested,0,station.Trees.Length-1)];
    }
    bool AtStation(string id,Station station)
    {
        var body=bodies[id];
        if(TryBuildingWorkPoint(id,station,out var workplace))
        {
            if(Vector3.Distance(body.transform.position,workplace)>1.6f)return false;
            if(!body.IsPresented)return true;
            var worker=body.GetComponent<PopulationLife>();
            return worker!=null&&worker.Activity=="Work"&&worker.IndustryWorking;
        }
        if(!body.IsPresented)
        {
            // Gathering and brewing require arrival even in abstract simulation.
            if(IsGatheringWork(id))
            {
                var worksite=Anchor(station);
                return worksite!=null&&HorizontalDistance(body.transform.position,worksite.position)<=23;
            }
            return true;
        }
        var life=body.GetComponent<PopulationLife>();if(life==null||life.Activity!="Work"||!life.IndustryWorking)return false;
        var anchor=Anchor(station);
        if(anchor==null)return false;
        return Vector3.Distance(body.transform.position,anchor.position)<(station.Trees.Length>0?5:23);
    }
    string[] Route(string origin,string destination)
    {
        if(origin==destination)return new[]{origin};
        var q=new Queue<string>();var prev=new Dictionary<string,string>(StringComparer.Ordinal);
        q.Enqueue(origin);prev.Add(origin,null);
        while(q.Count>0)
        {
            var here=q.Dequeue();
            foreach(var next in roads[here].OrderBy(x=>x,StringComparer.Ordinal))
            {
                if(prev.ContainsKey(next))continue;prev.Add(next,here);
                if(next==destination)
                {
                    var route=new List<string>();for(string at=next;at!=null;at=prev[at])route.Add(at);
                    route.Reverse();return route.ToArray();
                }
                q.Enqueue(next);
            }
        }
        return Array.Empty<string>();
    }
    Vector3 Centre(string town)
    {
        var root=sites[town];Vector3 sum=Vector3.zero;int n=0;
        foreach(Transform item in root)
        {
            if(item.name.StartsWith("NPC Construction")||item.name.StartsWith("Settlement dressing"))continue;
            sum+=item.position;n++;
        }
        return n==0?root.position:sum/n;
    }
    static float HorizontalDistance(Vector3 a,Vector3 b){a.y=b.y=0;return Vector3.Distance(a,b);}
    int Duration(string[] route)
    {
        float distance=0;
        for(int i=1;i<route.Length;i++){var a=Centre(route[i-1]);var b=Centre(route[i]);a.y=b.y=0;distance+=Vector3.Distance(a,b);}
        return Mathf.Max(1,Mathf.CeilToInt(distance/240f)); // balance: 240 world metres per working hour
    }
    int Inbound(string town,Good good)=>cargo.Where(c=>c.Destination==town&&c.Good==good).Sum(c=>c.Amount);
    int Requested(string town,Good good)=>requests.TryGetValue((town,good),out var n)?n:0;
    bool Dispatch(string from,string to,Good good,int count)
    {
        var route=Route(from,to);if(route.Length<2)return false;
        // A round trip ties up one resident until both delivery and the return journey are complete.
        // A visible resident must walk to the dispatch point; an abstract resident reports there in world time.
        var worker=roster.Sheets.Where(s=>s.Settlement==from&&!s.StoryProtected&&Available(s.StableId)&&
            CarrierRole(roster.OccupationOf(s.StableId)))
            .OrderBy(s=>roster.OccupationOf(s.StableId)==PopulationOccupation.Merchant||roster.OccupationOf(s.StableId)==PopulationOccupation.Courier||roster.OccupationOf(s.StableId)==PopulationOccupation.DockWorker?0:1)
            .FirstOrDefault();
        if(worker==null)return false;
        int amount=Math.Min(Cargo.CarryCapacity,count);
        if(!towns[from].Store.Take(good,amount))return false;
        int duration=Duration(route);
        if(!ProvisionCarrier(worker.StableId,from,duration)){towns[from].Store.Add(good,amount);return false;}
        cargo.Add(new Cargo{Id="cargo:"+(++nextCargo),Origin=from,Destination=to,Carrier=worker.StableId,
            Good=good,Amount=amount,HoursRemaining=duration,TotalHours=duration,Route=route,
            Departed=false});
        used.Add(worker.StableId);return true;
    }
    // Demand planning reserves local needs before exports. Inputs are recursively requested from
    // actual production sites; missing routes, workers or deposits prevent procurement.
    void Request(string town,Good good,int amount,int depth=0)
    {
        if(amount<=0||depth>12||!towns.ContainsKey(town))return;
        var key=(town,good);requests[key]=Math.Max(Requested(town,good),amount);
        int shortfall=requests[key]-towns[town].Store.Get(good)-Inbound(town,good);
        if(shortfall<=0)return;
        foreach(var donor in towns.Keys.Where(x=>x!=town).OrderBy(x=>DurationOrMax(x,town)).ThenBy(x=>x,StringComparer.Ordinal))
        {
            int surplus=towns[donor].Store.Get(good)-Requested(donor,good);
            if(surplus<=0)continue;
            if(Dispatch(donor,town,good,Math.Min(surplus,shortfall)))
                shortfall=requests[key]-towns[town].Store.Get(good)-Inbound(town,good);
            if(shortfall<=0)return;
        }
        var possible=facilities.Values.Where(f=>Route(f.Town,town).Length>0&&stations[f.Id].Roles.Any(role=>
            roster.Sheets.Any(s=>s.Settlement==f.Town&&!s.StoryProtected&&!roster.IsDead(s.StableId)&&roster.OccupationOf(s.StableId)==role)))
            .SelectMany(f=>f.Allowed.Select(id=>(facility:f,recipe:Recipes.Get(id))))
            .Where(x=>x.recipe.Output==good&&(x.facility.Active?x.facility.Order==x.recipe.Id:x.facility.Deposit>=x.recipe.DepositCost)&&
                (!goals.TryGetValue(x.facility.Id,out var existing)||existing==x.recipe.Id))
            .OrderBy(x=>x.facility.Town==town?0:DurationOrMax(x.facility.Town,town)+1)
            .ThenBy(x=>x.facility.Active&&x.facility.Order==x.recipe.Id?0:1)
            .ThenBy(x=>x.recipe.Inputs.All(q=>towns[x.facility.Town].Store.Get(q.Good)>=q.Amount)?0:1)
            .ThenBy(x=>x.facility.Id,StringComparer.Ordinal).ToArray();
        if(possible.Length==0)return;
        foreach(var choice in possible)
        {
            var f0=choice.facility;
            if(f0.Active){shortfall-=choice.recipe.Yield;if(shortfall<=0)break;continue;}
            if(goals.ContainsKey(f0.Id)){shortfall-=choice.recipe.Yield;if(shortfall<=0)break;continue;}
            goals[f0.Id]=choice.recipe.Id;
            foreach(var input in choice.recipe.Inputs)Request(f0.Town,input.Good,Requested(f0.Town,input.Good)+input.Amount,depth+1);
            shortfall-=choice.recipe.Yield;if(shortfall<=0)break;
        }
    }
    int DurationOrMax(string a,string b){var route=Route(a,b);return route.Length==0?int.MaxValue/2:Duration(route);}
    void Deliver()
    {
        if(Fabric!=null)Fabric.Receive(towns[Fabric.Town].Store,facilities.Values.Count(f=>f.Town==Fabric.Town&&f.Condition<60)+2);
        foreach(var town in towns.Values)
        {
            var demand=construction.Need(town.Id);
            int stone=Math.Min(demand.Stone,town.Store.Get(Good.Masonry));
            int maintenanceReserve=facilities.Values.Count(f=>f.Town==town.Id&&f.Condition<60);
            int timber=Math.Min(demand.Timber,Math.Max(0,town.Store.Get(Good.Timber)-maintenanceReserve));
            int cover=Math.Min(demand.Cover,town.Store.Get(Good.RoofCover));
            if(stone+timber+cover==0)continue;
            var delivered=new Supplies(stone,timber,cover);
            if(!construction.Receive(town.Id,delivered))continue;
            if(stone>0)town.Store.Take(Good.Masonry,stone);
            if(timber>0)town.Store.Take(Good.Timber,timber);
            if(cover>0)town.Store.Take(Good.RoofCover,cover);
        }
    }
    public void AdvanceTo(long target)
    {
        if(target<0||target<=hour)return;
        if(hour<0){hour=target;return;}
        hour=target;
        Daily(hour/24);
        used.Clear();requests.Clear();goals.Clear();
        AdvanceSurvival();
        ServeMead();
        if(!WorkHour(hour)){assignments.Clear();return;}
        foreach(var shipment in cargo.ToArray())
        {
            // A dead carrier strands cargo; the shipment remains on the ledger, never duplicates or vanishes.
            bool working=Duty(shipment.Carrier);
            used.Add(shipment.Carrier);
            if(!shipment.Departed)
            {
                var body=bodies[shipment.Carrier];
                if(working&&(!body.IsPresented||
                    TryGetDeparture(shipment.Carrier,out var dispatch)&&HorizontalDistance(body.transform.position,dispatch)<2.5f))
                    shipment.Departed=true;
                continue;
            }
            // Grouped carriers travel physically; do not advance their abstract delivery
            // until the companion and Iren have reached the same destination.
            var companion=bodies[shipment.Carrier];
            var life=companion.GetComponent<PopulationLife>();
            if(life!=null&&life.InPlayerGroup)
            {
                var destination=Centre(shipment.Returning?shipment.Origin:shipment.Destination);
                if(!life.GroupArrived(destination,15f))continue;
            }
            bool returning=shipment.Returning;
            if(working)PayWork(shipment.Carrier,shipment.Origin);
            if(shipment.Advance(working,towns[shipment.Destination].Store))cargo.Remove(shipment);
            else if(!returning&&shipment.Returning)Debug.Log("Industry cargo received: "+shipment.Destination+" "+shipment.Good);
            used.Add(shipment.Carrier); // no same-hour double work even on arrival
        }
        Deliver();
        // Register all local requisitions first, so a donor can't export another town's committed materials.
        foreach(var town in towns.Values)
        {
            var need=construction.Need(town.Id);
            requests[(town.Id,Good.Masonry)]=need.Stone;requests[(town.Id,Good.Timber)]=need.Timber;
            requests[(town.Id,Good.RoofCover)]=need.Cover;
        }
        if(Fabric!=null)foreach(var q in Fabric.Need())
        {
            int reserve=q.Good==Good.Iron||q.Good==Good.Timber?facilities.Values.Count(f=>f.Town==Fabric.Town&&f.Condition<60)+2:0;
            requests[(Fabric.Town,q.Good)]=Requested(Fabric.Town,q.Good)+q.Amount+reserve;
        }
        foreach(var town in towns.Values)
        {
            int population=roster.Sheets.Count(s=>s.Settlement==town.Id&&!roster.IsDead(s.StableId)&&!IsMigrating(s.StableId));
            requests[(town.Id,Good.Food)]=Math.Min(800,population*2);
            if(stations.ContainsKey(town.Id+":fishing"))requests[(town.Id,Good.Fish)]=Math.Min(200,population);
            requests[(town.Id,Good.Water)]=Math.Min(800,population*2);
            if(taprooms.ContainsKey(town.Id))requests[(town.Id,Good.Mead)]=Math.Min(24,Math.Max(6,population));
        }
        // Staffed workyards carry modest standing reserves even without a building project.
        // Targets are inventory floors, never outputs created by the planner.
        foreach(var station in stations.Values.Where(s=>s.Id.EndsWith(":bench",StringComparison.Ordinal)&&
            roster.Jobs.Any(j=>j.Settlement==s.Town&&s.Roles.Contains(j.Occupation)&&!string.IsNullOrEmpty(j.Occupant))))
        {
            requests[(station.Town,Good.Timber)]=Requested(station.Town,Good.Timber)+4;
            requests[(station.Town,Good.Masonry)]=Requested(station.Town,Good.Masonry)+4;
            requests[(station.Town,Good.RoofCover)]=Requested(station.Town,Good.RoofCover)+4;
            requests[(station.Town,Good.Iron)]=Math.Max(1,Requested(station.Town,Good.Iron));
        }
        // Prevent machine failure being an instant free repair. Maintenance is a worker task with parts.
        foreach(var facility in facilities.Values.Where(f=>f.Condition<60))
        {
            Request(facility.Town,Good.Timber,Math.Max(1,Requested(facility.Town,Good.Timber)));
            Request(facility.Town,Good.Iron,Math.Max(1,Requested(facility.Town,Good.Iron)));
        }
        StartHunts();
        foreach(var item in requests.ToArray())Request(item.Key.Item1,item.Key.Item2,item.Value);
        var oldAssignments=new Dictionary<string,Station>(assignments,StringComparer.Ordinal);
        assignments.Clear();
        // Give a real farmer a farm assignment; milk, eggs and managed slaughter feed the shared market.
        if(Wildlife!=null)
        foreach(var farm in stations.Values.Where(s=>s.Id.EndsWith(":grain",StringComparison.Ordinal)))
        {
            if(!Wildlife.CanHarvest(farm.Town,hour/24))continue;
            var worker=roster.Sheets.Where(s=>s.Settlement==farm.Town&&Available(s.StableId)&&
                !s.StoryProtected&&(roster.OccupationOf(s.StableId)==PopulationOccupation.Farmer||roster.OccupationOf(s.StableId)==PopulationOccupation.None))
                .OrderBy(s=>roster.OccupationOf(s.StableId)==PopulationOccupation.Farmer?0:1).ThenBy(s=>s.StableId,StringComparer.Ordinal).FirstOrDefault();
            if(worker==null)continue;
            assignments[worker.StableId]=farm;used.Add(worker.StableId);
            if(!AtStation(worker.StableId,farm))continue;
            var store=towns[farm.Town].Store;
            int shortage=Math.Max(0,Requested(farm.Town,Good.Food)-store.Get(Good.Food));
            if(Wildlife.Harvest(farm.Town,hour/24,shortage,n=>store.Add(Good.Food,n))>0)
                PayWork(worker.StableId,farm.Town);
        }
        if(Fabric!=null&&Fabric.Worksite() is Transform project)
        {
            var worker=roster.Sheets.Where(s=>s.Settlement==Fabric.Town&&!s.StoryProtected&&Available(s.StableId)&&
                (roster.OccupationOf(s.StableId)==PopulationOccupation.Repairer||roster.OccupationOf(s.StableId)==PopulationOccupation.Engineer||roster.OccupationOf(s.StableId)==PopulationOccupation.Smith))
                .OrderByDescending(s=>oldAssignments.TryGetValue(s.StableId,out var old)&&old.Id=="capital").FirstOrDefault();
            if(worker!=null)
            {
                var station=new Station{Id="capital",Town=Fabric.Town,Anchor=project};
                assignments[worker.StableId]=station;used.Add(worker.StableId);
                if(AtStation(worker.StableId,station)){Fabric.Work();PayWork(worker.StableId,Fabric.Town);}
            }
        }
        foreach(var facility in facilities.Values.OrderByDescending(f=>f.Condition<60).ThenByDescending(f=>f.Active).ThenBy(f=>f.Allowed.Contains(RecipeId.DrawWater)||f.Allowed.Contains(RecipeId.Bake)||f.Allowed.Contains(RecipeId.HarvestGrain)?0:f.Allowed.Contains(RecipeId.BrewMead)?2:1).ThenBy(f=>f.Id,StringComparer.Ordinal))
        {
            var station=stations[facility.Id];var store=towns[station.Town].Store;
            bool repair=facility.Condition<60&&store.Get(Good.Timber)>0&&store.Get(Good.Iron)>0;
            if(!repair&&!facility.Active&&!goals.ContainsKey(facility.Id))continue;
            if(!repair&&!facility.Active&&(!goals.TryGetValue(facility.Id,out var task)||!facility.CanStart(task,store)))continue;
            var eligible=roster.Sheets.Where(s=>s.Settlement==station.Town&&!s.StoryProtected&&Available(s.StableId)&&
                station.Roles.Contains(roster.OccupationOf(s.StableId))).OrderByDescending(s=>oldAssignments.TryGetValue(s.StableId,out var old)&&old==station);
            var worker=eligible.FirstOrDefault();
            if(worker==null)continue;
            string id=worker.StableId;assignments[id]=station;used.Add(id);
            if(!AtStation(id,station))continue;
            if(repair){if(facility.Repair(store))PayWork(id,station.Town);continue;}
            if(!facility.Active)
            {
                if(!goals.TryGetValue(facility.Id,out var recipe))continue;
                // Fermentation cannot consume water reserved for residents' survival.
                if(recipe==RecipeId.BrewMead&&store.Get(Good.Water)<ResidentReserve(station.Town)+Recipes.Get(recipe).Inputs.Where(q=>q.Good==Good.Water).Sum(q=>q.Amount))continue;
                if(!facility.Start(recipe,store))continue;
            }
            var key=(id,facility.Order);if(!skills.TryGetValue(key,out var experience))
            {experience=new Experience{Resident=id,Recipe=facility.Order};skills.Add(key,experience);}
            int effort=experience.Hours>=120?4:experience.Hours>=40?3:2;
            var condition=bodies[id].GetComponent<Covenant.Characters.Actions.CharacterActions>()?.Condition;
            if(condition!=null&&(!condition.Conscious||condition.Fatigue>=80||condition.Hunger>=75||condition.Thirst>=75))
                effort=condition.Conscious?1:0;
            int before=facility.Labor;
            bool finished=facility.Work(store,effort);
            if(finished||facility.Labor>before){experience.Hours=Math.Min(100000,experience.Hours+1);PayWork(id,station.Town);}
            if(finished){UpdateTrees(facility);Debug.Log("Industry output: "+facility.Town+" "+Recipes.Get(facility.Order).Output);}
        }
        Deliver();
    }
    void Daily(long day)
    {
        Fabric?.AdvanceDay(day);
        foreach(var f in facilities.Values)
        {
            var station=stations[f.Id];if(station.RenewalDays==0)continue;
            if(f.LastRegenDay<0){f.LastRegenDay=day;continue;}
            if(!f.Active&&day-f.LastRegenDay>=station.RenewalDays)
            {f.Deposit=f.InitialDeposit;f.LastRegenDay=day;UpdateTrees(f);}
        }
        foreach(var town in towns.Values)
        {
            if(town.LastRationDay>=day)continue;
            if(town.LastRationDay<0){town.LastRationDay=day;continue;}
            town.LastRationDay=day;
            RecordDailyShortages(town,day);
            // Slag is deposited in a tracked waste heap, not allowed to permanently clog all warehouses.
            int waste=town.Store.Get(Good.Slag);if(waste>0&&town.Store.Take(Good.Slag,waste))town.SlagDisposed+=waste;
        }
    }
    void UpdateTrees(Facility facility)
    {
        var site=stations[facility.Id];if(site.Trees.Length==0)return;
        int harvested=(facility.InitialDeposit-facility.Deposit)/6-(facility.Active?1:0);
        bool changed=false;
        for(int i=0;i<site.Trees.Length;i++)
            if(site.Trees[i]!=null&&site.Trees[i].gameObject.activeSelf!=(i>=harvested))
            {site.Trees[i].gameObject.SetActive(i>=harvested);changed=true;}
        if(changed)navigation.RequestGeometryRebuild();
    }
    public string Report(string town)
    {
        if(!towns.TryGetValue(town,out var t))return "Unknown settlement";
        var stock=Enum.GetValues(typeof(Good)).Cast<Good>().Where(g=>g!=Good.Count&&t.Store.Get(g)>0).Select(g=>g+"="+t.Store.Get(g));
        var work=facilities.Values.Where(f=>f.Town==town).Select(f=>f.Id.Substring(town.Length+1)+":"+(f.Active?f.Order.ToString():"idle")+"/"+f.Condition+"%");
        return town+" stock ["+string.Join(", ",stock)+"] stations ["+string.Join(", ",work)+"] food deficit="+t.FoodShortfall+" water deficit="+t.WaterShortfall+
            " mead served="+t.MeadServed+" hunts="+hunts.Values.Count(h=>h.Town==town)+" incoming="+cargo.Count(c=>c.Destination==town&&!c.Returning)+(Wildlife==null?"":" wildlife ["+Wildlife.Report(town)+"]");
    }
    public bool PlayerTrade(string town,Good good,Covenant.Inventory.InventoryModel player,int price,bool buy)
    {
        if(player==null||price<=0||(int)good<0||(int)good>=(int)Good.Count||!towns.TryGetValue(town,out var t))return false;
        string id="industry."+good;
        if(buy){
            if(t.MarketGold>long.MaxValue-price||player.Gold<price||!player.CanAdd(id,1)||!t.Store.Take(good,1))return false;
            if(!player.Add(id,1)){t.Store.Add(good,1);return false;}
            player.Debit(price);t.MarketGold+=price;return true;
        }
        if(t.MarketGold<price||player.Gold>long.MaxValue-price||player.Quantity(id)<1||!t.Store.Add(good,1))return false;
        if(!player.Remove(id,1)){t.Store.Take(good,1);return false;}
        t.MarketGold-=price;player.Credit(price);return true;
    }
    public bool PlayerWellNearby(Vector3 position)
    {
        return stations.Values.Any(s=>s.Anchor!=null&&s.Anchor.name.IndexOf("well",StringComparison.OrdinalIgnoreCase)>=0&&s.Recipes.Contains(RecipeId.DrawWater)&&Vector3.Distance(position,s.Anchor.position)<=4f);
    }
    public bool PlayerDrawWater(Vector3 position,Covenant.Inventory.InventoryModel player)
    {
        if(player==null||!player.CanAdd("industry.Water",1))return false;
        var station=stations.Values.Where(s=>s.Anchor!=null&&s.Anchor.name.IndexOf("well",StringComparison.OrdinalIgnoreCase)>=0&&s.Recipes.Contains(RecipeId.DrawWater)&&Vector3.Distance(position,s.Anchor.position)<=4f).OrderBy(s=>Vector3.Distance(position,s.Anchor.position)).FirstOrDefault();
        if(station==null||!facilities.TryGetValue(station.Id,out var facility)||facility.Deposit<1)return false;
        if(!player.Add("industry.Water",1))return false;
        facility.Deposit--;return true;
    }
    public int QuantityAt(string town,Good good)=>towns.TryGetValue(town,out var t)?t.Store.Get(good):0;
    public Snapshot Capture()=>new Snapshot{Hour=hour,NextCargo=nextCargo,Fabric=Fabric?.Capture(),Towns=towns.Values.OrderBy(t=>t.Id,StringComparer.Ordinal).ToArray(),
        Facilities=facilities.Values.OrderBy(f=>f.Id,StringComparer.Ordinal).ToArray(),Cargo=cargo.ToArray(),
        Skills=skills.Values.OrderBy(x=>x.Resident,StringComparer.Ordinal).ThenBy(x=>x.Recipe).ToArray(),Survival=CaptureSurvival(),Wildlife=Wildlife?.Capture(),Hunts=hunts.Values.OrderBy(h=>h.Hunter,StringComparer.Ordinal).ToArray()};
    public void Validate(Snapshot snapshot,Func<string,string> residence=null)
    {
        if(snapshot==null)return;
        if(snapshot.Hour< -1||snapshot.NextCargo<0||snapshot.Towns==null||snapshot.Facilities==null||snapshot.Cargo==null||
            snapshot.Towns.Length!=sites.Count||snapshot.Facilities.Length>stations.Count)throw new ArgumentException("Invalid industry snapshot");
        var seen=new HashSet<string>(StringComparer.Ordinal);
        foreach(var town in snapshot.Towns)
        {
            if(town==null||town.Id==null||!sites.ContainsKey(town.Id)||!seen.Add(town.Id)||town.Store==null)throw new ArgumentException("Invalid industry town");
            town.Store.Validate();
            if(town.MarketGold<0||town.FoodShortfall<0||town.WaterShortfall<0||town.SlagDisposed<0||town.MeadServed<0||town.LastRationDay< -1)throw new ArgumentException("Invalid ration ledger");
        }
        seen.Clear();
        foreach(var facility in snapshot.Facilities)
        {
            if(facility==null||facility.Id==null||!stations.TryGetValue(facility.Id,out var s)||!seen.Add(facility.Id)||
                facility.Town!=s.Town||facility.InitialDeposit>s.Deposit||facility.Allowed==null||!facility.Allowed.All(s.Recipes.Contains))
                throw new ArgumentException("Invalid industry facility identity");
            facility.Validate();
        }
        Fabric?.Validate(snapshot.Fabric);
        var learned=new HashSet<(string,RecipeId)>();
        foreach(var skill in snapshot.Skills??Array.Empty<Experience>())
        {
            if(skill==null||roster.SheetOf(skill.Resident)==null||skill.Hours<0||skill.Hours>100000||
                !learned.Add((skill.Resident,skill.Recipe)))throw new ArgumentException("Invalid industry experience");
            Recipes.Get(skill.Recipe);
        }
        seen.Clear();var carriers=new HashSet<string>(StringComparer.Ordinal);
        foreach(var shipment in snapshot.Cargo)
        {
            if(shipment==null)throw new ArgumentException("Invalid cargo");
            shipment.Validate();
            if(!seen.Add(shipment.Id)||!carriers.Add(shipment.Carrier)||(residence==null?roster.SheetOf(shipment.Carrier)?.Settlement:residence(shipment.Carrier))!=shipment.Origin||
                !sites.ContainsKey(shipment.Origin)||!sites.ContainsKey(shipment.Destination))throw new ArgumentException("Invalid shipment identity");
            for(int i=1;i<shipment.Route.Length;i++)
                if(!roads.TryGetValue(shipment.Route[i-1],out var links)||!links.Contains(shipment.Route[i]))throw new ArgumentException("Invalid trade road");
        }
        ValidateSurvival(snapshot.Survival,residence,carriers);
        ValidateHunts(snapshot.Hunts,residence,carriers);
        Wildlife?.Validate(snapshot.Wildlife);
    }
    public void Restore(Snapshot snapshot)
    {
        Validate(snapshot);Reset();
        if(snapshot!=null)
        {
            hour=snapshot.Hour;nextCargo=snapshot.NextCargo;towns.Clear();
            foreach(var t in snapshot.Towns){t.Store.Expand();towns.Add(t.Id,t);}
            foreach(var f in snapshot.Facilities)
            {
                var station=stations[f.Id];int consumed=f.InitialDeposit-f.Deposit;
                f.InitialDeposit=station.Deposit;f.Deposit=station.Deposit-consumed;f.Allowed=(RecipeId[])station.Recipes.Clone();
                facilities[f.Id]=f;
            }
            Fabric?.Restore(snapshot.Fabric);
            cargo.AddRange(snapshot.Cargo);
            RestoreSurvival(snapshot.Survival);
            Wildlife?.Restore(snapshot.Wildlife);
            foreach(var hunt in snapshot.Hunts??Array.Empty<HuntTask>())hunts.Add(hunt.Hunter,hunt);
            foreach(var skill in snapshot.Skills??Array.Empty<Experience>())skills.Add((skill.Resident,skill.Recipe),skill);
        }
        foreach(var f in facilities.Values)UpdateTrees(f);
    }
}
