using System;
using System.Collections.Generic;
using System.Linq;
using Covenant.Construction;
using UnityEngine;

/// <summary>World-level construction, independent of the lifetime of a streamed NPC body.
/// Existing settlements are authoritative; the director cannot found or relocate a settlement.</summary>
public sealed class SettlementConstruction
{
    [Serializable] public sealed class Project
    {
        public string Settlement, Plan, Sponsor;
        public BuildingStyle Style;
        public Vector3 Position;
        public float Yaw;
        public long StartedHour;
        public Supplies Stock,Delivered;
        public int SupplyVersion;
        public int[] Condition;
        public long LastWearDay=-1;
        public Supplies RepairStock;
        public ConstructionProgress Progress=new ConstructionProgress();
    }
    [Serializable] public sealed class State
    {
        public long LastHour=-1;
        public Project[] Projects=Array.Empty<Project>();
    }
    readonly PopulationRoster roster;
    readonly FreeWillController will;
    readonly PopulationNavigation navigation;
    readonly Transform world;
    readonly Dictionary<string,PopulationMember> bodies;
    readonly Dictionary<string,Transform> settlements=new(StringComparer.Ordinal);
    readonly Dictionary<string,Project> projects=new(StringComparer.Ordinal);
    readonly Dictionary<string,long> nextSurvey=new(StringComparer.Ordinal);
    readonly Dictionary<string,Transform> visuals=new(StringComparer.Ordinal);
    readonly Dictionary<string,GameObject> markers=new(StringComparer.Ordinal);
    readonly Dictionary<BuildingStyle,Material[]> palettes=new();
    readonly List<Material> ownedMaterials=new();
    readonly Dictionary<string,Material> sourceMaterials=new(StringComparer.OrdinalIgnoreCase);
    readonly Terrain[] terrain;
    long lastHour=-1;
    public event Action<Project,string> Completed;
    public Func<string,bool> IndustryBusy;
    public int ProjectCount=>projects.Count;

    public SettlementConstruction(PopulationRoster roster,FreeWillController will,PopulationNavigation nav,Transform world,PopulationMember[] members)
    {
        this.roster=roster;this.will=will;navigation=nav;this.world=world;
        bodies=members.ToDictionary(m=>m.Sheet.StableId,StringComparer.Ordinal);
        if(world==null){terrain=Array.Empty<Terrain>();return;}
        terrain=world.GetComponentsInChildren<Terrain>(true);
        foreach(Transform civ in world)
            if(civ.name.StartsWith("C0",StringComparison.Ordinal)&&!civ.name.StartsWith("C06",StringComparison.Ordinal))
                foreach(Transform town in civ)settlements.Add(civ.name+"/"+town.name,town);
        foreach(var renderer in world.GetComponentsInChildren<Renderer>(true))
            foreach(var mat in renderer.sharedMaterials)
                if(mat!=null&&!sourceMaterials.ContainsKey(mat.name))sourceMaterials.Add(mat.name,mat);
    }

    static bool Skilled(PopulationOccupation occupation)=>occupation==PopulationOccupation.Repairer||occupation==PopulationOccupation.Engineer||occupation==PopulationOccupation.Smith;
    bool Eligible(string id)
    {
        var sheet=roster.SheetOf(id);
        return sheet!=null&&!sheet.StoryProtected&&!roster.IsDead(id)&&Skilled(roster.OccupationOf(id));
    }
    static bool WorkHour(long hour)
    {
        long day=hour%24;
        return day>=7&&day<10||day>=11&&day<13||day>=14&&day<18;
    }
    static BuildingStyle Style(string settlement)
    {
        if(settlement.StartsWith("C01"))return BuildingStyle.Ember;
        if(settlement.StartsWith("C02"))return BuildingStyle.River;
        if(settlement.StartsWith("C03"))return BuildingStyle.Strait;
        if(settlement.StartsWith("C04"))return BuildingStyle.Highland;
        return BuildingStyle.Free;
    }
    static bool Finished(Project p)=>p.Progress.Completed==ConstructionPlan.WorkshopModuleCount;
    public Supplies Need(string town)
    {
        if(!projects.TryGetValue(town,out var p))return new Supplies();
        if(Finished(p))return RepairNeed(p);
        var total=ConstructionPlan.Total(p.Plan);
        return new Supplies(total.Stone-p.Delivered.Stone,total.Timber-p.Delivered.Timber,total.Cover-p.Delivered.Cover);
    }
    public bool Receive(string town,Supplies delivered)
    {
        if(!delivered.Valid||!projects.TryGetValue(town,out var p)||!Need(town).Covers(delivered))return false;
        if(Finished(p))
        {
            p.RepairStock=new Supplies(p.RepairStock.Stone+delivered.Stone,p.RepairStock.Timber+delivered.Timber,p.RepairStock.Cover+delivered.Cover);
            return true;
        }
        p.Delivered=new Supplies(p.Delivered.Stone+delivered.Stone,p.Delivered.Timber+delivered.Timber,p.Delivered.Cover+delivered.Cover);
        p.Stock=new Supplies(p.Stock.Stone+delivered.Stone,p.Stock.Timber+delivered.Timber,p.Stock.Cover+delivered.Cover);
        Show(p,p.Progress.Completed);
        return true;
    }
    public bool CanWork(string id)
    {
        if(!Eligible(id))return false;
        if(!projects.TryGetValue(roster.SheetOf(id).Settlement,out var p))return false;
        if(Finished(p))return Repairable(p)>=0;
        return p.Progress.Labor>0||p.Stock.Covers(ConstructionPlan.Modules(p.Plan)[p.Progress.Completed].Cost);
    }
    public bool TryGetWorksite(string id,out Vector3 position,out Vector3 building)
    {
        position=building=default;
        if(!CanWork(id)||IndustryBusy?.Invoke(id)==true)return false;
        var sheet=roster.SheetOf(id);
        if(!projects.TryGetValue(sheet.Settlement,out var p))return false;
        building=p.Position;
        // Stand outside the entrance, with deterministic lateral spacing for different workers.
        uint hash=2166136261;
        unchecked{foreach(char c in id)hash=(hash^c)*16777619;}
        position=p.Position+Quaternion.Euler(0,p.Yaw,0)*new Vector3((hash%5-2f)*.65f,0,-4.05f);
        if(Ground(position,out float y,p.Style==BuildingStyle.Ember))position.y=y;
        return true;
    }

    public void AdvanceTo(long hour)
    {
        if(hour<0||world==null||hour<=lastHour)return;
        // World clock is advanced by simulation only. No wall-clock or load-time construction.
        // Evaluate the current duty hour once, not a fabricated catch-up for missing hours.
        if(lastHour<0){lastHour=hour;return;}
        lastHour=hour;
        foreach(var project in projects.Values.Where(Finished))Age(project,hour);
        if(!WorkHour(hour))return;
        var groups=roster.Sheets.Where(s=>Eligible(s.StableId)&&will.Get(s.StableId)?.Action==FreeWillController.Intent.Duty)
            .GroupBy(s=>s.Settlement,StringComparer.Ordinal);
        foreach(var group in groups)
        {
            if(!settlements.TryGetValue(group.Key,out var town))continue;
            if(!projects.TryGetValue(group.Key,out var p))
            {
                // One initial workshop per existing town. A qualified NPC initiates it;
                // no player involvement, no new towns, no forced reassignment of jobs.
                if(nextSurvey.TryGetValue(group.Key,out var next)&&hour<next)continue;
                nextSurvey[group.Key]=hour+4;
                var sponsor=group.First();
                var anchor=PopulationWorkplaces.Find(town,roster.OccupationOf(sponsor.StableId),bodies[sponsor.StableId].transform.position);
                if(anchor==null)anchor=PopulationWorkplaces.Find(town,bodies[sponsor.StableId].transform.position,"marketstall","market stall","warehouse","barn");
                if(anchor==null||!Survey(town,anchor,out var centre,out var yaw))continue;
                p=new Project{Settlement=group.Key,Plan=ConstructionPlan.Workshop,Sponsor=sponsor.StableId,
                    Style=Style(group.Key),Position=centre,Yaw=yaw,StartedHour=hour,
                    SupplyVersion=1,Stock=new Supplies(),Delivered=new Supplies()};
                projects.Add(group.Key,p);Show(p,0);
                Debug.Log("NPC construction commissioned: "+p.Settlement+" by "+p.Sponsor);
                continue; // commissioning is not construction labour
            }
            var workers=group.Where(s=>CanContribute(s.StableId,p)).Select(s=>s.StableId).Take(4).ToArray();
            if(workers.Length==0)continue;
            if(Finished(p))
            {
                foreach(var worker in workers)
                {
                    int index=Repairable(p);if(index<0)break;
                    p.RepairStock=p.RepairStock.Spend(RepairCost(ConstructionPlan.Modules(p.Plan)[index]));
                    p.Condition[index]=Math.Min(1000,p.Condition[index]+100);
                    Debug.Log("NPC repaired "+p.Settlement+" module "+index);
                }
                continue;
            }
            int previous=p.Progress.Completed;
            p.Progress.Contribute(ConstructionPlan.Modules(p.Plan),ref p.Stock,workers.Length);
            Show(p,previous);
            if(p.Progress.Completed!=previous)
            {
                if(Finished(p))
                {
                    Age(p,hour);
                    Debug.Log("NPC construction completed: "+p.Settlement);
                    Completed?.Invoke(p,workers[0]);
                }
            }
        }
    }
    static Supplies RepairCost(Module module)
    {
        if(module.Kind==PartKind.Roof)return new Supplies(0,0,1);
        if(module.Kind==PartKind.Foundation)return new Supplies(1,0,0);
        return new Supplies(0,1,0);
    }
    static void Age(Project p,long hour)
    {
        var modules=ConstructionPlan.Modules(p.Plan);long day=hour/24;
        if(p.Condition==null||p.Condition.Length==0)
        {
            p.Condition=Enumerable.Repeat(1000,modules.Length).ToArray();
            p.LastWearDay=day;return;
        }
        if(p.LastWearDay<0){p.LastWearDay=day;return;}
        if(day<=p.LastWearDay)return;
        long elapsed=Math.Min(1000,day-p.LastWearDay);
        for(int i=0;i<modules.Length;i++)
        {
            int rate=modules[i].Kind==PartKind.Roof?6:modules[i].Kind==PartKind.Foundation?1:3;
            p.Condition[i]=Math.Max(0,p.Condition[i]-(int)(elapsed*rate));
        }
        p.LastWearDay=day;
    }
    static Supplies RepairNeed(Project p)
    {
        if(p.Condition==null)return new Supplies();
        var modules=ConstructionPlan.Modules(p.Plan);var total=new Supplies();
        for(int i=0;i<p.Condition.Length;i++)
        {
            if(p.Condition[i]>900)continue;
            var cost=RepairCost(modules[i]);total.Stone+=cost.Stone;total.Timber+=cost.Timber;total.Cover+=cost.Cover;
        }
        return new Supplies(Math.Max(0,total.Stone-p.RepairStock.Stone),Math.Max(0,total.Timber-p.RepairStock.Timber),
            Math.Max(0,total.Cover-p.RepairStock.Cover));
    }
    static int Repairable(Project p)
    {
        if(p.Condition==null)return -1;
        var modules=ConstructionPlan.Modules(p.Plan);int best=-1;
        for(int i=0;i<p.Condition.Length;i++)
            if(p.Condition[i]<=900&&p.RepairStock.Covers(RepairCost(modules[i]))&&(best<0||p.Condition[i]<p.Condition[best]))best=i;
        return best;
    }
    bool CanContribute(string id,Project p)
    {
        if(!CanWork(id)||IndustryBusy?.Invoke(id)==true)return false;
        var body=bodies[id];
        // Streamed-out workers participate abstractly via their roster, duty and simulation hour.
        if(!body.gameObject.activeInHierarchy)return true;
        var life=body.GetComponent<PopulationLife>();
        if(life==null||!life.HasRoutine||life.Activity!="Work")return false;
        if(!TryGetWorksite(id,out var work,out _))return false;
        return Vector3.Distance(body.transform.position,work)<2.2f;
    }

    Terrain Tile(Vector3 point)
    {
        foreach(var tile in terrain)
        {
            var p=tile.transform.position;var size=tile.terrainData.size;
            if(point.x>=p.x&&point.x<p.x+size.x&&point.z>=p.z&&point.z<p.z+size.z)return tile;
        }
        return null;
    }
    bool Ground(Vector3 point,out float y,bool allowAsh=false)
    {
        y=0;var tile=Tile(point);if(tile==null)return false;
        var pos=tile.transform.position;var data=tile.terrainData;var size=data.size;
        float u=(point.x-pos.x)/size.x,v=(point.z-pos.z)/size.z;
        y=tile.SampleHeight(point)+pos.y;
        if(y<=19.5f||data.GetSteepness(u,v)>9)return false;
        int x=Mathf.Clamp((int)(u*data.alphamapWidth),0,data.alphamapWidth-1);
        int z=Mathf.Clamp((int)(v*data.alphamapHeight),0,data.alphamapHeight-1);
        var weights=data.GetAlphamaps(x,z,1,1);
        float grass=0,blocked=0;
        for(int i=0;i<data.terrainLayers.Length;i++)
        {
            var layer=data.terrainLayers[i];if(layer==null)continue;
            var name=layer.name.ToLowerInvariant();
            if(name.Contains("grass")||allowAsh&&name.Contains("ash"))grass+=weights[0,0,i];
            if(name.Contains("paving")||name.Contains("dirt")||name.Contains("sand")||name.Contains("road")||!allowAsh&&name.Contains("ash"))blocked+=weights[0,0,i];
        }
        return grass>.35f&&blocked<.2f;
    }
    bool Survey(Transform town,Transform anchor,out Vector3 centre,out float yaw)
    {
        centre=default;yaw=0;
        Bounds envelope=new Bounds(anchor.position,Vector3.zero);
        var obstructions=new List<Bounds>();
        foreach(Transform child in town)
        {
            if(child.name.StartsWith("Settlement dressing")||child.name.StartsWith("NPC Construction"))continue;
            foreach(var renderer in child.GetComponentsInChildren<Renderer>())
                if(renderer.enabled){envelope.Encapsulate(renderer.bounds);obstructions.Add(renderer.bounds);}
        }
        // No extension of authored settlement bounds. Reject unsafe or occupied plots rather than forcing a build.
        for(int ring=0;ring<4;ring++)
        for(int n=0;n<16;n++)
        {
            float angle=n*22.5f*Mathf.Deg2Rad;
            var point=anchor.position+new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*(9+ring*5);
            const float extent=ConstructionPlan.PlotHalfExtent;
            if(point.x-extent<envelope.min.x||point.x+extent>envelope.max.x||
                point.z-extent<envelope.min.z||point.z+extent>envelope.max.z)continue;
            float minimum=float.MaxValue,maximum=float.MinValue;bool clear=true;
            for(int x=-2;x<=2&&clear;x++)
            for(int z=-2;z<=2;z++)
            {
                if(!Ground(point+new Vector3(x*extent*.5f,0,z*extent*.5f),out float ground,town.parent.name.StartsWith("C01",StringComparison.Ordinal))){clear=false;break;}
                minimum=Mathf.Min(minimum,ground);maximum=Mathf.Max(maximum,ground);
            }
            if(!clear||maximum-minimum>.35f)continue;
            point.y=maximum+.03f;
            var plotBounds=new Bounds(point+Vector3.up*3,new Vector3(extent*2,7,extent*2));
            if(obstructions.Any(b=>b.Intersects(plotBounds)))continue;
            if(Physics.OverlapBox(point+Vector3.up*3,new Vector3(extent,3.5f,extent),Quaternion.identity,~0,QueryTriggerInteraction.Ignore)
                .Any(c=>!(c is TerrainCollider)&&c.transform.IsChildOf(world)))continue;
            if(projects.Values.Any(p=>Mathf.Abs(p.Position.x-point.x)<extent*2&&Mathf.Abs(p.Position.z-point.z)<extent*2))continue;
            // Entrance faces the existing workplace, snapped to cardinal axes so the surveyed footprint remains valid.
            Vector3 toward=anchor.position-point;
            yaw=Mathf.Round((Mathf.Atan2(-toward.x,-toward.z)*Mathf.Rad2Deg)/90)*90;
            centre=point;return true;
        }
        return false;
    }

    Material Surface(string name,Color fallback)
    {
        if(sourceMaterials.TryGetValue(name,out var mat)&&mat.shader!=null&&mat.shader.isSupported&&mat.shader.name!="Hidden/InternalErrorShader")return mat;
        var shader=Shader.Find("Standard");
        if(shader==null)throw new InvalidOperationException("Built-in Standard shader is unavailable for construction");
        mat=new Material(shader){name="Construction "+name,color=fallback};
        ownedMaterials.Add(mat);return mat;
    }
    Material[] Palette(BuildingStyle style)
    {
        if(palettes.TryGetValue(style,out var palette))return palette;
        var stone=style==BuildingStyle.Ember?"basalt":style==BuildingStyle.Strait?"sandstone":"ashlar";
        var roof=style==BuildingStyle.Ember?"terracotta":style==BuildingStyle.Free?"thatch":style==BuildingStyle.River?"greentile":"slate";
        palette=new[]{Surface(stone,new Color(.34f,.31f,.27f)),Surface("darktimber",new Color(.22f,.13f,.07f)),
            Surface("plaster",new Color(.68f,.59f,.43f)),Surface(roof,new Color(.31f,.25f,.19f)),
            Surface("iron",new Color(.19f,.19f,.18f))};
        palettes.Add(style,palette);return palette;
    }
    void Show(Project p,int previous)
    {
        if(!visuals.TryGetValue(p.Settlement,out var root)||root==null)
        {
            root=new GameObject("NPC Construction - "+p.Plan).transform;
            root.SetParent(settlements[p.Settlement],false);root.SetPositionAndRotation(p.Position,Quaternion.Euler(0,p.Yaw,0));
            visuals[p.Settlement]=root;previous=0;
        }
        var modules=ConstructionPlan.Modules(p.Plan);
        for(int i=previous;i<p.Progress.Completed;i++)ModularGeometry.Place(root,modules[i],p.Style,Palette(p.Style));
        if(markers.TryGetValue(p.Settlement,out var old)&&old!=null){old.SetActive(false);UnityEngine.Object.Destroy(old);}
        markers.Remove(p.Settlement);
        if(!Finished(p))markers.Add(p.Settlement,ModularGeometry.MarkWorksite(root,Palette(p.Style),p.Stock));
        if(previous!=p.Progress.Completed){Physics.SyncTransforms();navigation.RequestGeometryRebuild();}
    }
    public State Capture()=>new State{LastHour=lastHour,Projects=projects.Values.OrderBy(p=>p.Settlement,StringComparer.Ordinal).ToArray()};
    public void Validate(State state)
    {
        if(state==null)return; // legacy saves predate construction
        if(state.LastHour< -1||state.Projects==null)throw new ArgumentException("Invalid construction state");
        var seen=new HashSet<string>(StringComparer.Ordinal);
        foreach(var p in state.Projects)
        {
            if(p==null||p.Settlement==null||!settlements.ContainsKey(p.Settlement)||!seen.Add(p.Settlement)||
                roster.SheetOf(p.Sponsor)?.Settlement!=p.Settlement||p.Style!=Style(p.Settlement)||
                p.StartedHour<0||p.StartedHour>state.LastHour||p.Progress==null||
                !Finite(p.Position.x)||!Finite(p.Position.y)||!Finite(p.Position.z)||!Finite(p.Yaw))
                throw new ArgumentException("Invalid construction project");
            var modules=ConstructionPlan.Modules(p.Plan);p.Progress.Validate(modules,p.Stock);
            if(!p.RepairStock.Valid||p.RepairStock.Stone+p.RepairStock.Timber+p.RepairStock.Cover>modules.Length||
                p.LastWearDay< -1||p.LastWearDay>state.LastHour/24||
                (p.Condition!=null&&p.Condition.Length!=0&&(p.Condition.Length!=modules.Length||p.Condition.Any(c=>c<0||c>1000))))
                throw new ArgumentException("Invalid building maintenance state");
            var total=ConstructionPlan.Total(p.Plan);
            if(p.SupplyVersion!=0&&p.SupplyVersion!=1)throw new ArgumentException("Unknown construction supply version");
            // Legacy projects retain their finite original allocation; new projects never receive free materials.
            var remaining=p.SupplyVersion==0?total:p.Delivered;
            if(!total.Covers(remaining))throw new ArgumentException("Invalid construction deliveries");
            int consumed=p.Progress.Completed+(p.Progress.Labor>0?1:0);
            for(int i=0;i<consumed;i++)remaining=remaining.Spend(modules[i].Cost);
            if(p.Stock.Stone!=remaining.Stone||p.Stock.Timber!=remaining.Timber||p.Stock.Cover!=remaining.Cover)
                throw new ArgumentException("Construction supply ledger does not balance");
        }
    }
    static bool Finite(float value)=>!float.IsNaN(value)&&!float.IsInfinity(value);
    public void Restore(State state)
    {
        Validate(state);
        foreach(var root in visuals.Values)if(root!=null){root.gameObject.SetActive(false);UnityEngine.Object.Destroy(root.gameObject);}
        visuals.Clear();markers.Clear();projects.Clear();nextSurvey.Clear();lastHour=state?.LastHour??-1;
        foreach(var p in state?.Projects??Array.Empty<Project>())
        {
            if(p.SupplyVersion==0){p.Delivered=ConstructionPlan.Total(p.Plan);p.SupplyVersion=1;}
            projects.Add(p.Settlement,p);
            Show(p,0);
        }
        navigation.RequestGeometryRebuild();
    }
    public void Dispose()
    {
        foreach(var root in visuals.Values)if(root!=null)UnityEngine.Object.Destroy(root.gameObject);
        foreach(var material in ownedMaterials)if(material!=null)UnityEngine.Object.Destroy(material);
    }
}
