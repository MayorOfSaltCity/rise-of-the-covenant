using System;
using System.Collections.Generic;
using System.Linq;
using Covenant.Industry;
using UnityEngine;

/// <summary>Embodied capital of the actual authored city. Orders consume manufactured
/// materials and on-site labour before returning a structure to service.</summary>
public sealed class HearthspireFabric
{
    [Serializable] public sealed class Material { public Good Kind; public int Amount; }
    [Serializable] public sealed class Archetype { public string Prefab; public int Count; public Material[] Goods; }
    [Serializable] public sealed class Bill { public int StructureCount; public Archetype[] Archetypes; public Archetype Infrastructure; }
    [Serializable] public sealed class Asset
    {
        public string Id; public int Condition=10000, Labor; public bool Commissioned,Hidden;
        public int[] Reserved=new int[(int)Good.Count];
    }
    [Serializable] public sealed class State { public long Day=-1; public Asset[] Assets; public string Active; }
    readonly Dictionary<string,Transform> anchors=new(StringComparer.Ordinal);
    readonly Dictionary<string,Archetype> plans=new(StringComparer.Ordinal);
    readonly Dictionary<string,Asset> assets=new(StringComparer.Ordinal);
    readonly PopulationNavigation navigation;
    public string Town {get;}
    long day=-1;
    string active;
    public int Count=>assets.Count;
    public int Pending=>assets.Values.Count(a=>a.Commissioned);
    public int Healthy=>assets.Values.Count(a=>a.Condition>=9800&&!a.Commissioned);
    static string Prefab(string name)
    {
        switch(name)
        {
            case "Temple of the First Flame":return "EmberTemple";
            case "Market arch":case "City gates":return "GateArch";
            case "Records office":return "RecordsOffice";
            case "City archive":return "Archive";
            case "Watchtower":return "WatchTower";
            case "Communal furnace":return "CommunalFurnace";
            case "Detention yard":return "DetentionYard";
            case "Burial grounds":return "Graves";
            case "Keeper of Passage shrine":return "Shrine";
            default:return name;
        }
    }
    public HearthspireFabric(string town,Transform root,PopulationNavigation navigation)
    {
        Town=town;this.navigation=navigation;
        var file=Resources.Load<TextAsset>("HearthspireFabric");
        if(file==null)throw new InvalidOperationException("Missing Hearthspire capital bill");
        var bill=JsonUtility.FromJson<Bill>(file.text);
        var catalogue=bill.Archetypes.ToDictionary(x=>x.Prefab,StringComparer.Ordinal);
        var counts=new Dictionary<string,int>();
        foreach(Transform item in root)
        {
            if(!catalogue.TryGetValue(Prefab(item.name),out var plan))continue;
            string kind=plan.Prefab;
            counts.TryGetValue(kind,out int n);counts[kind]=++n;
            string id=kind+":"+n;
            anchors.Add(id,item);plans.Add(id,plan);assets.Add(id,new Asset{Id=id});
        }
        if(assets.Count!=bill.StructureCount||bill.Archetypes.Any(p=>!counts.TryGetValue(p.Prefab,out var count)||count!=p.Count))
            Debug.LogError("Hearthspire capital bill does not match scene: "+assets.Count+"/"+bill.StructureCount+". Re-survey authored architecture.");
        if(bill.Infrastructure!=null)
        {
            const string id="PavedStreets:1";
            var gate=root.Find("Market arch")??root;
            anchors.Add(id,gate);plans.Add(id,bill.Infrastructure);assets.Add(id,new Asset{Id=id});
        }
    }
    void Visibility(string id,bool visible){if(!id.StartsWith("PavedStreets:",StringComparison.Ordinal))anchors[id].gameObject.SetActive(visible);}
    public void Reset()
    {
        day=-1;active=null;
        foreach(var id in anchors.Keys){assets[id]=new Asset{Id=id};Visibility(id,true);}
    }
    // Scenario/war damage can commission exactly the same structure, not a substituted prefab.
    public bool Damage(string id,int amount)
    {
        if(amount<=0||!assets.TryGetValue(id,out var a)||a.Commissioned)return false;
        a.Condition=Math.Max(0,a.Condition-amount);
        if(a.Condition==0){a.Commissioned=true;a.Hidden=true;Visibility(id,false);navigation.RequestGeometryRebuild();}
        return true;
    }
    // Explicit reconstruction scenario. Existing city is never erased automatically on boot.
    public void CommissionAll()
    {
        foreach(var a in assets.Values){a.Commissioned=true;a.Condition=0;}
    }
    public void AdvanceDay(long current)
    {
        if(current<=day)return;
        if(day<0){day=current;return;}
        day=current;
        foreach(var a in assets.Values)
        {
            if(a.Commissioned||a.Id==active)continue;
            // Stagger wear deterministically by stable asset identity; no wall-clock ageing.
            uint hash=2166136261;unchecked{foreach(char c in a.Id)hash=(hash^c)*16777619;}
            a.Condition=Math.Max(0,a.Condition-(1+(int)(hash%3)));
            if(a.Condition==0) {a.Commissioned=true;a.Hidden=true;Visibility(a.Id,false);navigation.RequestGeometryRebuild();}
        }
    }
    Asset Select()
    {
        if(active!=null)return assets[active];
        var a=assets.Values.Where(x=>x.Commissioned||x.Condition<9800)
            .OrderByDescending(x=>x.Commissioned).ThenBy(x=>x.Condition).ThenBy(x=>x.Id,StringComparer.Ordinal).FirstOrDefault();
        if(a!=null)active=a.Id;return a;
    }
    // Reserve a frozen bill at selection. Wear on the active job stops until work finishes.
    int Required(Asset a,Material q)=>a.Commissioned?q.Amount:Math.Max(1,(q.Amount+99)/100);
    public IEnumerable<Quantity> Need()
    {
        var a=Select();if(a==null)yield break;
        foreach(var q in plans[a.Id].Goods)
        {
            int n=Required(a,q)-a.Reserved[(int)q.Kind];if(n>0)yield return new Quantity(q.Kind,n);
        }
    }
    public void Receive(Stock stock,int maintenanceReserve)
    {
        var a=Select();if(a==null)return;
        foreach(var q in Need().ToArray())
        {
            int n=Math.Min(q.Amount,Math.Max(0,stock.Get(q.Good)-(q.Good==Good.Iron||q.Good==Good.Timber?maintenanceReserve:0)));
            if(n>0&&stock.Take(q.Good,n))a.Reserved[(int)q.Good]+=n;
        }
    }
    public Transform Worksite()
    {
        var a=Select();return a!=null&&!Need().Any()?anchors[a.Id]:null;
    }
    public void Work()
    {
        var a=Select();if(a==null||Need().Any())return;
        int labor=Math.Max(1,(a.Reserved.Sum()+3)/4);
        if(++a.Labor<labor)return;
        a.Condition=10000;a.Commissioned=false;a.Hidden=false;a.Reserved=new int[(int)Good.Count];a.Labor=0;
        Visibility(a.Id,true);navigation.RequestGeometryRebuild();active=null;
    }
    public State Capture()=>new State{Day=day,Active=active,Assets=assets.Values.OrderBy(x=>x.Id,StringComparer.Ordinal).ToArray()};
    public void Validate(State state)
    {
        if(state==null)return;
        if(state.Day< -1||state.Assets==null||state.Assets.Length!=assets.Count||state.Assets.Any(a=>a==null||a.Id==null||!assets.ContainsKey(a.Id)||a.Condition<0||a.Condition>10000||a.Labor<0||a.Reserved==null||a.Reserved.Length!=(int)Good.Count||a.Reserved.Any(n=>n<0))||
            state.Assets.Select(a=>a.Id).Distinct().Count()!=assets.Count||state.Active!=null&&!assets.ContainsKey(state.Active))
            throw new ArgumentException("Invalid Hearthspire capital state");
        foreach(var a in state.Assets)
        {
            var limits=plans[a.Id].Goods.ToDictionary(q=>q.Kind,q=>Required(a,q));
            for(int i=0;i<a.Reserved.Length;i++)if(a.Reserved[i]>(limits.TryGetValue((Good)i,out var n)?n:0))
                throw new ArgumentException("Invalid capital order materials");
            if(a.Id!=state.Active&&(a.Labor!=0||a.Reserved.Any(n=>n!=0)))throw new ArgumentException("Inactive capital order");
            if(a.Labor>Math.Max(1,(a.Reserved.Sum()+3)/4)||a.Commissioned!=(a.Condition==0))throw new ArgumentException("Invalid capital job");
        }
    }
    public void Restore(State state)
    {
        Validate(state);Reset();if(state==null)return;
        day=state.Day;active=state.Active;
        foreach(var a in state.Assets){assets[a.Id]=a;Visibility(a.Id,!a.Hidden);}
    }
}
