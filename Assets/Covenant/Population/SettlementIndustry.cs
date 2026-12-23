using System;
using System.Collections.Generic;
using System.Linq;
using Covenant.Industry;
using Covenant.Construction;
using UnityEngine;

/// <summary>Settlement-owned industry, independent of camera visibility and player progress.
    /// Links are copied from the authored trade roads, not generated from geographic proximity.</summary>
public sealed class SettlementIndustry
{
    [Serializable] public sealed class Town
    {
        public string Id;public Stock Store=new Stock();
    }
    [Serializable] public sealed class Experience
    {public string Resident;public RecipeId Recipe;public int Hours;}
    [Serializable] public sealed class Snapshot
    {
        public long Hour=-1,NextCargo;
        public Town[] Towns=Array.Empty<Town>();public Facility[] Facilities=Array.Empty<Facility>();
        public Cargo[] Cargo=Array.Empty<Cargo>();public Experience[] Skills=Array.Empty<Experience>();
    }
    sealed class Station
    {
        public string Id,Town;public Transform Anchor;public RecipeId[] Recipes;
        public int Deposit;public Transform[] Trees=Array.Empty<Transform>();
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
        Reset();
    }
    void Link(string a,string b)
    {
        var first=sites.Keys.SingleOrDefault(x=>x.EndsWith("/"+a,StringComparison.Ordinal));
        var second=sites.Keys.SingleOrDefault(x=>x.EndsWith("/"+b,StringComparison.Ordinal));
        if(first==null||second==null)return;
        roads[first].Add(second);roads[second].Add(first);
    }
    void Add(string town,string suffix,Transform anchor,int deposit,RecipeId[] recipes,PopulationOccupation[] roles,Transform[] trees=null)
    {
        if(anchor==null)return;
        string id=town+":"+suffix;
        stations.Add(id,new Station{Id=id,Town=town,Anchor=anchor,Deposit=deposit,Recipes=recipes,Roles=roles,Trees=trees??Array.Empty<Transform>()});
    }
    void Discover(string town,Transform site)
    {
        Transform Find(params string[] terms)=>PopulationWorkplaces.Find(site,site.position,terms);
        var mine=Find("mine head");
        Add(town,"stone",mine,384,new[]{RecipeId.Quarry},new[]{PopulationOccupation.Miner});
        Add(town,"ore",mine,240,new[]{RecipeId.Mine},new[]{PopulationOccupation.Miner});
        var forge=Find("forge stall","forgestall","communal furnace","great furnace","forge");
        Add(town,"forge",forge,0,new[]{RecipeId.Smelt,RecipeId.Charcoal,RecipeId.Tiles},
            new[]{PopulationOccupation.Smith,PopulationOccupation.Engineer});
        // An existing trade site hosts a small woodworking/masonry bench, not a newly invented settlement.
        var bench=forge!=null?forge:Find("workshop","repair","water mill","warehouse","marketstall","market stall","barn");
        Add(town,"bench",bench,0,new[]{RecipeId.Saw,RecipeId.Masonry,RecipeId.Shingles,RecipeId.Charcoal},
            new[]{PopulationOccupation.Repairer,PopulationOccupation.Smith,PopulationOccupation.Engineer,PopulationOccupation.DockWorker});
        var treesRoot=site.Find("Settlement dressing (generated)/Trees");
        if(treesRoot!=null&&treesRoot.childCount>0)
        {
            var trees=treesRoot.Cast<Transform>().ToArray();
            Add(town,"woodlot",trees[0],trees.Length*6,new[]{RecipeId.FellTree},
                new[]{PopulationOccupation.Farmer,PopulationOccupation.Repairer,PopulationOccupation.Smith,PopulationOccupation.DockWorker},trees);
        }
    }
    void Reset()
    {
        hour=-1;nextCargo=0;towns.Clear();facilities.Clear();cargo.Clear();skills.Clear();assignments.Clear();used.Clear();requests.Clear();goals.Clear();
        foreach(var id in sites.Keys)
        {
            var town=new Town{Id=id};towns.Add(id,town);
            // Explicit finite opening raw inventories. No manufactured construction goods or recurring freebies.
            if(stations.ContainsKey(id+":bench"))town.Store.Add(Good.Logs,60);
            if(stations.ContainsKey(id+":forge")){town.Store.Add(Good.Clay,48);town.Store.Add(Good.Charcoal,24);}
        }
        foreach(var station in stations.Values)
            facilities.Add(station.Id,new Facility{Id=station.Id,Town=station.Town,Deposit=station.Deposit,
                InitialDeposit=station.Deposit,Allowed=(RecipeId[])station.Recipes.Clone()});
    }
    static bool WorkHour(long h)=>h%24>=7&&h%24<10||h%24>=11&&h%24<13||h%24>=14&&h%24<18;
    bool Duty(string id)=>!roster.IsDead(id)&&will.Get(id)?.Action==FreeWillController.Intent.Duty;
    bool CarrierRole(PopulationOccupation role)=>role==PopulationOccupation.Merchant||role==PopulationOccupation.Courier||
        role==PopulationOccupation.DockWorker||role==PopulationOccupation.Miner||role==PopulationOccupation.Smith||
        role==PopulationOccupation.Repairer||role==PopulationOccupation.Farmer||role==PopulationOccupation.Engineer;
    bool Available(string id)=>Duty(id)&&!used.Contains(id)&&!IsCarrier(id)&&!construction.CanWork(id);
    public bool IsCarrier(string id)=>cargo.Any(c=>c.Carrier==id);
    public bool IsAway(string id)=>cargo.Any(c=>c.Carrier==id&&c.Departed);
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
    public bool BusyThisHour(string id)=>used.Contains(id)||IsCarrier(id);
    public bool TryGetWorksite(string id,out Vector3 point,out Vector3 target)
    {
        point=target=default;
        if(!assignments.TryGetValue(id,out var station)||!Duty(id)||IsCarrier(id))return false;
        var anchor=Anchor(station);if(anchor==null)return false;
        target=anchor.position;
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
        var body=bodies[id];if(!body.gameObject.activeInHierarchy)return true;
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
        var worker=roster.Sheets.FirstOrDefault(s=>s.Settlement==from&&!s.StoryProtected&&Available(s.StableId)&&
            CarrierRole(roster.OccupationOf(s.StableId)));
        if(worker==null)return false;
        int amount=Math.Min(Cargo.CarryCapacity,count);
        if(!towns[from].Store.Take(good,amount))return false;
        int duration=Duration(route);
        cargo.Add(new Cargo{Id="cargo:"+(++nextCargo),Origin=from,Destination=to,Carrier=worker.StableId,
            Good=good,Amount=amount,HoursRemaining=duration,TotalHours=duration,Route=route,
            Departed=false});
        used.Add(worker.StableId);return true;
    }
    // Demand planning reserves local needs before exports. Inputs are recursively requested from
    // actual production sites; missing routes, workers or deposits prevent procurement.
    void Request(string town,Good good,int amount,int depth=0)
    {
        if(amount<=0||depth>6||!towns.ContainsKey(town))return;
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
            roster.Jobs.Any(j=>j.Settlement==f.Town&&j.Occupation==role&&!string.IsNullOrEmpty(j.Occupant))))
            .SelectMany(f=>f.Allowed.Select(id=>(facility:f,recipe:Recipes.Get(id))))
            .Where(x=>x.recipe.Output==good&&(x.facility.Active&&x.facility.Order==x.recipe.Id||x.facility.Deposit>=x.recipe.DepositCost)&&
                (!goals.TryGetValue(x.facility.Id,out var existing)||existing==x.recipe.Id))
            .OrderBy(x=>x.facility.Town==town?0:DurationOrMax(x.facility.Town,town)+1)
            .ThenBy(x=>x.facility.Active&&x.facility.Order==x.recipe.Id?0:1)
            .ThenBy(x=>x.recipe.Inputs.All(q=>towns[x.facility.Town].Store.Get(q.Good)>=q.Amount)?0:1)
            .ThenBy(x=>x.facility.Id,StringComparer.Ordinal).ToArray();
        if(possible.Length==0)return;
        var choice=possible[0];var f0=choice.facility;
        if(f0.Active)return;
        goals[f0.Id]=choice.recipe.Id;
        foreach(var input in choice.recipe.Inputs)Request(f0.Town,input.Good,input.Amount,depth+1);
    }
    int DurationOrMax(string a,string b){var route=Route(a,b);return route.Length==0?int.MaxValue/2:Duration(route);}
    void Deliver()
    {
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
        used.Clear();requests.Clear();goals.Clear();
        if(!WorkHour(hour)){assignments.Clear();return;}
        foreach(var shipment in cargo.ToArray())
        {
            // A dead carrier strands cargo; the shipment remains on the ledger, never duplicates or vanishes.
            bool working=Duty(shipment.Carrier);
            used.Add(shipment.Carrier);
            if(!shipment.Departed)
            {
                var body=bodies[shipment.Carrier];
                if(working&&(!body.gameObject.activeInHierarchy||
                    TryGetDeparture(shipment.Carrier,out var dispatch)&&HorizontalDistance(body.transform.position,dispatch)<2.5f))
                    shipment.Departed=true;
                continue;
            }
            bool returning=shipment.Returning;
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
            Request(facility.Town,Good.Iron,1);
        }
        foreach(var item in requests.ToArray())Request(item.Key.Item1,item.Key.Item2,item.Value);
        var oldAssignments=new Dictionary<string,Station>(assignments,StringComparer.Ordinal);
        assignments.Clear();
        foreach(var facility in facilities.Values.OrderBy(f=>f.Id,StringComparer.Ordinal))
        {
            var station=stations[facility.Id];var store=towns[station.Town].Store;
            bool repair=facility.Condition<60&&store.Get(Good.Timber)>0&&store.Get(Good.Iron)>0;
            if(!repair&&!facility.Active&&!goals.ContainsKey(facility.Id))continue;
            var eligible=roster.Sheets.Where(s=>s.Settlement==station.Town&&!s.StoryProtected&&Available(s.StableId)&&
                station.Roles.Contains(roster.OccupationOf(s.StableId))).OrderByDescending(s=>oldAssignments.TryGetValue(s.StableId,out var old)&&old==station);
            var worker=eligible.FirstOrDefault();
            if(worker==null)continue;
            string id=worker.StableId;assignments[id]=station;used.Add(id);
            if(!AtStation(id,station))continue;
            if(repair){facility.Repair(store);continue;}
            if(!facility.Active)
            {
                if(!goals.TryGetValue(facility.Id,out var recipe)||!facility.Start(recipe,store))continue;
            }
            var key=(id,facility.Order);if(!skills.TryGetValue(key,out var experience))
            {experience=new Experience{Resident=id,Recipe=facility.Order};skills.Add(key,experience);}
            int effort=experience.Hours>=120?4:experience.Hours>=40?3:2;
            var condition=bodies[id].GetComponent<Covenant.Characters.Actions.CharacterActions>()?.Condition;
            if(condition!=null&&(!condition.Conscious||condition.Fatigue>=80||condition.Hunger>=75||condition.Thirst>=75))
                effort=condition.Conscious?1:0;
            int before=facility.Labor;
            bool finished=facility.Work(store,effort);
            if(finished||facility.Labor>before)experience.Hours=Math.Min(100000,experience.Hours+1);
            if(finished){UpdateTrees(facility);Debug.Log("Industry output: "+facility.Town+" "+Recipes.Get(facility.Order).Output);}
        }
        Deliver();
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
    public int QuantityAt(string town,Good good)=>towns.TryGetValue(town,out var t)?t.Store.Get(good):0;
    public Snapshot Capture()=>new Snapshot{Hour=hour,NextCargo=nextCargo,Towns=towns.Values.OrderBy(t=>t.Id,StringComparer.Ordinal).ToArray(),
        Facilities=facilities.Values.OrderBy(f=>f.Id,StringComparer.Ordinal).ToArray(),Cargo=cargo.ToArray(),
        Skills=skills.Values.OrderBy(x=>x.Resident,StringComparer.Ordinal).ThenBy(x=>x.Recipe).ToArray()};
    public void Validate(Snapshot snapshot)
    {
        if(snapshot==null)return;
        if(snapshot.Hour< -1||snapshot.NextCargo<0||snapshot.Towns==null||snapshot.Facilities==null||snapshot.Cargo==null||
            snapshot.Towns.Length!=sites.Count||snapshot.Facilities.Length!=stations.Count)throw new ArgumentException("Invalid industry snapshot");
        var seen=new HashSet<string>(StringComparer.Ordinal);
        foreach(var town in snapshot.Towns)
        {
            if(town==null||town.Id==null||!sites.ContainsKey(town.Id)||!seen.Add(town.Id)||town.Store==null)throw new ArgumentException("Invalid industry town");
            town.Store.Validate();
        }
        seen.Clear();
        foreach(var facility in snapshot.Facilities)
        {
            if(facility==null||facility.Id==null||!stations.TryGetValue(facility.Id,out var s)||!seen.Add(facility.Id)||
                facility.Town!=s.Town||facility.InitialDeposit!=s.Deposit||facility.Allowed==null||!facility.Allowed.SequenceEqual(s.Recipes))
                throw new ArgumentException("Invalid industry facility identity");
            facility.Validate();
        }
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
            if(!seen.Add(shipment.Id)||!carriers.Add(shipment.Carrier)||roster.SheetOf(shipment.Carrier)?.Settlement!=shipment.Origin||
                !sites.ContainsKey(shipment.Origin)||!sites.ContainsKey(shipment.Destination))throw new ArgumentException("Invalid shipment identity");
            for(int i=1;i<shipment.Route.Length;i++)
                if(!roads.TryGetValue(shipment.Route[i-1],out var links)||!links.Contains(shipment.Route[i]))throw new ArgumentException("Invalid trade road");
        }
    }
    public void Restore(Snapshot snapshot)
    {
        Validate(snapshot);Reset();
        if(snapshot!=null)
        {
            hour=snapshot.Hour;nextCargo=snapshot.NextCargo;towns.Clear();facilities.Clear();
            foreach(var t in snapshot.Towns)towns.Add(t.Id,t);
            foreach(var f in snapshot.Facilities)facilities.Add(f.Id,f);
            cargo.AddRange(snapshot.Cargo);
            foreach(var skill in snapshot.Skills??Array.Empty<Experience>())skills.Add((skill.Resident,skill.Recipe),skill);
        }
        foreach(var f in facilities.Values)UpdateTrees(f);
    }
}
