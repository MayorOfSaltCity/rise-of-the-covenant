using System;
using System.Collections.Generic;
using System.Linq;
using Covenant.Industry;
using Covenant.Characters.Actions;
using Covenant.Integration;
using UnityEngine;

/// <summary>Personal means of survival, sharing and migration against the existing finite industry ledger.
/// All durable decisions and transfers use observed simulation hours; presentation never creates stock.</summary>
public sealed partial class SettlementIndustry
{
    public enum SurvivalAction { None, Eat, Drink, Buy, AskCharity, Share, Scavenge, Steal, Relocate }
    [Serializable] public sealed class SurvivalAccount
    {
        public string Id,Target,Destination;
        public long Gold,LastFoodDay=-1,LastWaterDay=-1,LastReliefFoodDay=-1,LastReliefWaterDay=-1,LastWageDay=-1,LastMeadDay=-1;
        public int Food,Water,HungerHours,ThirstHours,UnmetHours,TravelHours;
        public long PlanHour,RetryAfter;
        public SurvivalAction FailedAction;
        public Good FailedGood;
        public bool Departed;
        public Good Good;
        public SurvivalAction Action;
    }
    const int PersonalCapacity=4;
    readonly Dictionary<string,SurvivalAccount> survival=new(StringComparer.Ordinal);
    public event Action<string,Vector3> Relocated;
    public event Action<string,string,string,long> FoodTheft;
    public event Action<string,string,Good> FoodShared;
    public Func<string,string,int> Affinity;
    public string DescribeSurvival(string id)
    {
        if(!survival.TryGetValue(id,out var a)||Condition(id)==null)return "";
        var c=Condition(id);
        return $"Actual hunger {Mathf.RoundToInt(c.Hunger)}/100; thirst {Mathf.RoundToInt(c.Thirst)}/100; personal portions {a.Food}, water {a.Water}, gold {a.Gold}. Current intention: {a.Action}."+
            (a.Action==SurvivalAction.Relocate?" Considering travelling to "+a.Destination+".":"")+
            " These are current needs and intentions, not proof that an action has succeeded. Local supplies are finite.";
    }
    public SurvivalAction SurvivalActivity(string id)=>survival.TryGetValue(id,out var a)?a.Action:SurvivalAction.None;
    public bool IsMigrating(string id)=>survival.TryGetValue(id,out var a)&&a.Departed&&a.Action==SurvivalAction.Relocate;
    PhysicalCondition Condition(string id)=>bodies.TryGetValue(id,out var body)?body.GetComponent<CharacterActions>()?.Condition:null;
    void ResetSurvival()
    {
        survival.Clear();
        // Opening personal inventories represent provisions already owned before the simulation starts.
        // Keep municipal opening stock separate so residents do not all compete for supplies on day one.
        // Restore replaces these defaults with the saved accounts, including empty inventories.
        foreach (var sheet in roster.Sheets)
        {
            int provisions = roster.IsDead(sheet.StableId) ? 0 : PersonalCapacity;
            survival.Add(sheet.StableId, new SurvivalAccount
            {
                Id = sheet.StableId,
                Gold = sheet.InitialOccupation == PopulationOccupation.Merchant ? 12 : 8,
                Food = provisions,
                Water = provisions
            });
        }
    }
    bool ProvisionCarrier(string id,string town,int duration)
    {
        // A freight worker must have provisions for the round trip before committing the cargo.
        // Workday breaks are covered by the conservative duration multiplier, without inventing resources.
        if(!survival.TryGetValue(id,out var a)||!towns.TryGetValue(town,out var t))return false;
        int neededFood=Mathf.Clamp(Mathf.CeilToInt(duration*4f/60f),1,PersonalCapacity);
        int neededWater=Mathf.Clamp(Mathf.CeilToInt(duration*4f/45f),1,PersonalCapacity);
        int food=Math.Max(0,neededFood-a.Food),water=Math.Max(0,neededWater-a.Water);
        if(t.Store.Get(Good.Food)+t.Store.Get(Good.Fish)<food||t.Store.Get(Good.Water)<water)return false;
        int bread=Math.Min(food,t.Store.Get(Good.Food));
        if(!t.Store.Take(Good.Food,bread)&&bread>0)return false;
        int fish=food-bread;
        if(!t.Store.Take(Good.Fish,fish)&&fish>0){if(bread>0)t.Store.Add(Good.Food,bread);return false;}
        if(!t.Store.Take(Good.Water,water)&&water>0){if(bread>0)t.Store.Add(Good.Food,bread);if(fish>0)t.Store.Add(Good.Fish,fish);return false;}
        a.Food+=food;a.Water+=water;return true;
    }
    public int FoodPrice(string town,Good good)
    {
        int stock=QuantityAt(town,good);
        return (good==Good.Water?1:2)+(stock<10?1:0);
    }
    void PayWork(string id,string town)
    {
        if(!survival.TryGetValue(id,out var a)||!towns.TryGetValue(town,out var t)||t.MarketGold<=0||
           a.LastWageDay==hour/24||a.Gold==long.MaxValue)return;
        // A finite municipal wage, once per day after real work; payments circulate through purchases.
        int pay=(int)Math.Min(2,Math.Min(t.MarketGold,long.MaxValue-a.Gold));
        if(pay<=0)return;t.MarketGold-=pay;a.Gold+=pay;a.LastWageDay=hour/24;
    }
    public Vector3 ResidencePoint(string town)
    {
        if(!sites.TryGetValue(town,out var site))return Vector3.zero;
        var anchor=PopulationWorkplaces.Find(site,Centre(town),"market","well","hall","gate","barn");
        return anchor==null?Centre(town):Approach(anchor,Centre(town));
    }
    Vector3 Approach(Transform anchor,Vector3 from)
    {
        Vector3 d=from-anchor.position;d.y=0;
        if(d.sqrMagnitude<.01f)d=Vector3.forward;
        float radius=3;
        var renderers=anchor.GetComponentsInChildren<Renderer>();
        if(anchor!=null&&renderers.Length>0){var b=renderers[0].bounds;foreach(var r in renderers)b.Encapsulate(r.bounds);radius=Mathf.Clamp(Mathf.Max(b.extents.x,b.extents.z)+1.5f,3,18);}
        return anchor.position+d.normalized*radius;
    }
    Transform SupplyAnchor(string town,bool trade)
    {
        if(!sites.TryGetValue(town,out var site))return null;
        return trade?PopulationWorkplaces.Find(site,Centre(town),"marketstall","market stall","market","warehouse","general store"):
            PopulationWorkplaces.Find(site,Centre(town),"market","warehouse","barn","well","hall","dock","forge");
    }
    Good AvailableFood(Town t)=>t.Store.Get(Good.Food)>0?Good.Food:Good.Fish;
    bool IsWater(Good good)=>good==Good.Water;
    int Portions(SurvivalAccount a,Good good)=>IsWater(good)?a.Water:a.Food;
    void AddPortion(SurvivalAccount a,Good good,int n){if(IsWater(good))a.Water+=n;else a.Food+=n;}
    void ClearPlan(SurvivalAccount a)
    {
        a.Action=SurvivalAction.None;a.Target=null;a.Destination=null;a.TravelHours=0;a.Departed=false;
        will.ReleaseSurvival(a.Id,hour);
    }
    bool Plan(SurvivalAccount a,SurvivalAction action,Good good,string target=null,string destination=null)
    {
        if(!will.ChooseSurvival(a.Id,hour))return false;
        a.Action=action;a.Good=good;a.Target=target;a.Destination=destination;a.PlanHour=hour;
        used.Add(a.Id);return true;
    }
    bool TryShopCustomer(string id,out Vector3 point)
    {
        point=default;
        if(!survival.TryGetValue(id,out var a)||a.Action!=SurvivalAction.Buy)return false;
        var sheet=roster.SheetOf(id);
        if(sheet==null||string.IsNullOrEmpty(sheet.Settlement))return false;
        var interior=BuildingInterior.On(SupplyAnchor(sheet.Settlement,true));
        return interior!=null&&interior.TryPoint(BuildingInterior.Activity.Customer,id,out point);
    }
    public bool SurvivalUsesBuildingPoint(string id)=>TryShopCustomer(id,out _);

    public bool TrySurvivalTarget(string id,out Vector3 point)
    {
        point=default;
        if(!survival.TryGetValue(id,out var a)||!bodies.TryGetValue(id,out var body))return false;
        string town=roster.SheetOf(id)?.Settlement;if(town==null||!sites.ContainsKey(town))return false;
        Transform anchor=null;
        switch(a.Action)
        {
            case SurvivalAction.Buy:
                if(TryShopCustomer(id,out point))return true;
                anchor=SupplyAnchor(town,true);break;
            case SurvivalAction.AskCharity:
            case SurvivalAction.Steal: anchor=SupplyAnchor(town,false);break;
            case SurvivalAction.Share:
                if(string.IsNullOrEmpty(a.Target)||!bodies.TryGetValue(a.Target,out var donor)||roster.IsDead(a.Target)||IsAway(a.Target))return false;
                Vector3 d=body.transform.position-donor.transform.position;d.y=0;
                point=donor.transform.position+(d.sqrMagnitude>.01f?d.normalized:Vector3.forward)*1.5f;return true;
            case SurvivalAction.Scavenge:
                if(string.IsNullOrEmpty(a.Target)||!stations.TryGetValue(a.Target,out var station))return false;
                anchor=station.Anchor;break;
            case SurvivalAction.Relocate:
                if(a.Departed||string.IsNullOrEmpty(a.Destination)||!sites.ContainsKey(a.Destination))return false;
                anchor=PopulationWorkplaces.Find(sites[town],Centre(town),"city gates","gate","market","road","warehouse","barn","well")??SupplyAnchor(town,false);
                if(anchor==null)return false;
                point=Approach(anchor,Centre(a.Destination));return true;
            default:return false;
        }
        if(anchor==null)return false;point=Approach(anchor,body.transform.position);return true;
    }
    bool Reached(SurvivalAccount a)
    {
        if(TryShopCustomer(a.Id,out var customer))return Vector3.Distance(bodies[a.Id].transform.position,customer)<=1.6f;
        return TrySurvivalTarget(a.Id,out var position)&&HorizontalDistance(bodies[a.Id].transform.position,position)<=4&&Mathf.Abs(bodies[a.Id].transform.position.y-position.y)<5;
    }
    bool NeedFood(PhysicalCondition c)=>c.Hunger>=30;
    bool NeedWater(PhysicalCondition c)=>c.Thirst>=35;
    public bool CanConsumePersonal(string id)
    {
        if(!survival.TryGetValue(id,out var a)||roster.IsDead(id)||Condition(id)?.Conscious!=true)return false;
        return will.Get(id)?.Action==FreeWillController.Intent.Survival&&
            (a.Action==SurvivalAction.Eat&&a.Food>0||a.Action==SurvivalAction.Drink&&a.Water>0);
    }
    public bool ConsumePersonal(string id,out Nutrition nutrition)
    {
        nutrition=default;if(!CanConsumePersonal(id))return false;
        var a=survival[id];bool drink=a.Action==SurvivalAction.Drink;
        if(drink){a.Water--;a.LastWaterDay=hour/24;}else{a.Food--;a.LastFoodDay=hour/24;}
        nutrition=new Nutrition(drink?0:40,drink?60:0);ClearPlan(a);return true;
    }
    bool ConsumeAbstract(SurvivalAccount a,PhysicalCondition c)
    {
        if(!ConsumePersonal(a.Id,out var nutrition))return false;
        c.Nourish(nutrition.Food,nutrition.Water);return true;
    }
    bool FindSource(string town,Good need,out string station)
    {
        // Glean edible grain at existing fields, fish at actual shoreline workplaces, or draw from a well.
        // Each portion depletes the very same renewable deposit used by industrial harvest orders.
        var allowed=need==Good.Water?new[]{RecipeId.DrawWater}:new[]{RecipeId.Fish,RecipeId.HarvestGrain};
        station=stations.Values.Where(s=>s.Town==town&&s.Anchor!=null&&s.Recipes.Any(allowed.Contains)&&
            facilities.TryGetValue(s.Id,out var f)&&!f.Active&&f.Deposit>0)
            .OrderBy(s=>s.Id,StringComparer.Ordinal).Select(s=>s.Id).FirstOrDefault();
        return station!=null;
    }
    bool CanShare(SurvivalAccount donor,SurvivalAccount receiver,Good good)
    {
        if(donor.Id==receiver.Id||roster.IsDead(donor.Id)||IsAway(donor.Id)||IsCarrier(donor.Id)||roster.SheetOf(donor.Id)?.Settlement!=roster.SheetOf(receiver.Id)?.Settlement||
            Portions(donor,good)==0||Condition(donor.Id)?.Conscious!=true)return false;
        var c=Condition(donor.Id);var identity=bodies[donor.Id].GetComponent<NpcIdentity>();
        float empathy=identity==null ? .5f : identity.Personality.Empathy;
        float trust=Mathf.Clamp((Affinity?.Invoke(donor.Id,receiver.Id)??0)/100f,-1,1);
        return (IsWater(good)?c.Thirst:c.Hunger)<35&&empathy+trust*.35f>=.45f&&will.Get(donor.Id)?.Action!=FreeWillController.Intent.Fight;
    }
    string FindDonor(SurvivalAccount receiver,Good good,IEnumerable<SurvivalAccount> local)
        =>local.Where(a=>CanShare(a,receiver,good)).OrderBy(a=>HorizontalDistance(bodies[receiver.Id].transform.position,bodies[a.Id].transform.position))
            .ThenBy(a=>a.Id,StringComparer.Ordinal).Select(a=>a.Id).FirstOrDefault();
    bool TryAcquisition(SurvivalAccount a,Town town)
    {
        if(!Reached(a)||Portions(a,a.Good)>=PersonalCapacity)return false;
        Good good=a.Good;
        switch(a.Action)
        {
            case SurvivalAction.Buy:
                int price=FoodPrice(town.Id,good);
                if(a.Gold<price||town.MarketGold>long.MaxValue-price||!town.Store.Take(good,1))return false;
                a.Gold-=price;town.MarketGold+=price;AddPortion(a,good,1);
                // Buy a second portion when the market has spare stock, for later use or sharing.
                int reserve=FoodPrice(town.Id,good);
                if(Portions(a,good)<PersonalCapacity&&town.Store.Get(good)>10&&a.Gold>=reserve&&town.MarketGold<=long.MaxValue-reserve&&town.Store.Take(good,1))
                {a.Gold-=reserve;town.MarketGold+=reserve;AddPortion(a,good,1);}
                return true;
            case SurvivalAction.AskCharity:
                if((IsWater(good)?a.LastReliefWaterDay:a.LastReliefFoodDay)==hour/24||!town.Store.Take(good,1))return false;
                if(IsWater(good))a.LastReliefWaterDay=hour/24;else a.LastReliefFoodDay=hour/24;
                AddPortion(a,good,1);return true;
            case SurvivalAction.Share:
                if(string.IsNullOrEmpty(a.Target)||!survival.TryGetValue(a.Target,out var donor)||!CanShare(donor,a,good))return false;
                AddPortion(donor,good,-1);AddPortion(a,good,1);FoodShared?.Invoke(donor.Id,a.Id,good);return true;
            case SurvivalAction.Scavenge:
                if(string.IsNullOrEmpty(a.Target)||!facilities.TryGetValue(a.Target,out var f)||f.Town!=town.Id||f.Active||f.Deposit<=0)return false;
                if(!f.Allowed.Any(r=>IsWater(good)?r==RecipeId.DrawWater:r==RecipeId.Fish||r==RecipeId.HarvestGrain))return false;
                f.Deposit--;AddPortion(a,good,1);return true;
            case SurvivalAction.Steal:
                if(!town.Store.Take(good,1))return false;
                AddPortion(a,good,1);FoodTheft?.Invoke(a.Id,town.Id,good.ToString(),hour);return true;
            default:return false;
        }
    }
    bool RetryAllowed(SurvivalAccount a,SurvivalAction action,Good good)=>a.FailedAction!=action||a.FailedGood!=good||hour>=a.RetryAfter;
    void FailPlan(SurvivalAccount a){a.FailedAction=a.Action;a.FailedGood=a.Good;a.RetryAfter=hour+6;ClearPlan(a);}
    bool SelectSupply(SurvivalAccount a,Town town,PhysicalCondition c,IEnumerable<SurvivalAccount> local)
    {
        bool water=NeedWater(c)&&(c.Thirst>=c.Hunger||!NeedFood(c));Good good=water?Good.Water:AvailableFood(town);
        if((water&&!NeedWater(c))||(!water&&!NeedFood(c)))return false;
        if(Portions(a,good)>0)return Plan(a,water?SurvivalAction.Drink:SurvivalAction.Eat,good);
        if(IsCarrier(a.Id))return false; // no stock acquisition mid-cargo journey
        bool inStock=town.Store.Get(good)>0;
        if(inStock&&RetryAllowed(a,SurvivalAction.Buy,good)&&a.Gold>=FoodPrice(town.Id,good)&&SupplyAnchor(town.Id,true)!=null)
            return Plan(a,SurvivalAction.Buy,good);
        string donor=FindDonor(a,good,local);
        if(donor!=null&&RetryAllowed(a,SurvivalAction.Share,good))return Plan(a,SurvivalAction.Share,good,donor);
        if(inStock&&RetryAllowed(a,SurvivalAction.AskCharity,good)&&(water?a.LastReliefWaterDay:a.LastReliefFoodDay)!=hour/24&&SupplyAnchor(town.Id,false)!=null)
            return Plan(a,SurvivalAction.AskCharity,good);
        if(RetryAllowed(a,SurvivalAction.Scavenge,good)&&FindSource(town.Id,good,out var source))return Plan(a,SurvivalAction.Scavenge,good,source);
        var identity=bodies[a.Id].GetComponent<NpcIdentity>();
        float desperation=water?c.Thirst:c.Hunger;
        if(inStock&&RetryAllowed(a,SurvivalAction.Steal,good)&&desperation>=80&&identity!=null&&identity.Personality.Aggression+identity.Personality.Impulsivity+
            identity.Personality.SelfPreservation-identity.Personality.Empathy>=1.15f&&SupplyAnchor(town.Id,false)!=null)
            return Plan(a,SurvivalAction.Steal,good);
        // If the most urgent need has no remedy, still take available personal supplies for the other.
        if(water&&NeedFood(c)&&a.Food>0)return Plan(a,SurvivalAction.Eat,Good.Food);
        if(!water&&NeedWater(c)&&a.Water>0)return Plan(a,SurvivalAction.Drink,Good.Water);
        return false;
    }
    bool TryPlanMigration(SurvivalAccount a,Town town)
    {
        if(a.UnmetHours<24||!RetryAllowed(a,SurvivalAction.Relocate,Good.Food)||IsCarrier(a.Id)||!roads.TryGetValue(town.Id,out var neighbours))return false;
        var condition=Condition(a.Id);bool thirst=condition!=null&&condition.Thirst>=condition.Hunger;
        int Supply(Town t)=>thirst?t.Store.Get(Good.Water):t.Store.Get(Good.Food)+t.Store.Get(Good.Fish);
        var destination=neighbours.Where(n=>roster.CanRelocate(a.Id,n)&&towns.ContainsKey(n)&&
            towns[n].Store.Get(Good.Food)+towns[n].Store.Get(Good.Fish)>0&&towns[n].Store.Get(Good.Water)>0&&Supply(towns[n])>Supply(town))
            .OrderBy(n=>DurationOrMax(town.Id,n)).ThenBy(n=>n,StringComparer.Ordinal).FirstOrDefault();
        if(destination==null)return false;
        if(!Plan(a,SurvivalAction.Relocate,Good.Food,destination:destination))return false;
        a.TravelHours=Duration(Route(town.Id,destination));return true;
    }
    bool ContinueMigration(SurvivalAccount a,Town town,PhysicalCondition c)
    {
        if(a.Destination==null||!roster.CanRelocate(a.Id,a.Destination)||!roads[town.Id].Contains(a.Destination)){ClearPlan(a);return false;}
        if(!will.ChooseSurvival(a.Id,hour))return true;
        used.Add(a.Id);
        if(!a.Departed){if(Reached(a)){a.Departed=true;}else if(hour-a.PlanHour>=6){FailPlan(a);}return true;}
        // In transit a resident carries and consumes only their own provisions, never draws town rations.
        if(NeedWater(c)&&a.Water>0){a.Water--;a.LastWaterDay=hour/24;c.Nourish(0,60);}
        if(NeedFood(c)&&a.Food>0){a.Food--;a.LastFoodDay=hour/24;c.Nourish(40,0);}
        if(--a.TravelHours>0)return true;
        string destination=a.Destination;
        if(roster.Relocate(a.Id,destination))
        {
            a.UnmetHours=0;ClearPlan(a);Relocated?.Invoke(a.Id,ResidencePoint(destination));return true;
        }
        ClearPlan(a);return true;
    }
    void AdvanceSurvival()
    {
        var living=roster.Sheets.Where(s=>!roster.IsDead(s.StableId)&&s.Settlement!=null&&towns.ContainsKey(s.Settlement)).ToArray();
        if(living.Length==0)return;
        // Rotate processing order each observed hour rather than permanently favouring low stable IDs.
        var local=living.GroupBy(s=>s.Settlement).ToDictionary(g=>g.Key,g=>g.Select(s=>survival[s.StableId]).ToArray());
        for(int i=0;i<living.Length;i++)
        {
            var sheet=living[(int)((hour+i)%living.Length)];var a=survival[sheet.StableId];var c=Condition(a.Id);
            if(c==null||!c.Conscious)continue;
            var town=towns[sheet.Settlement];
            if(c.Hunger>=95)a.HungerHours=Math.Min(10000,a.HungerHours+1);else a.HungerHours=0;
            if(c.Thirst>=95)a.ThirstHours=Math.Min(10000,a.ThirstHours+1);else a.ThirstHours=0;
            if(c.Hunger>=70||c.Thirst>=75)a.UnmetHours=Math.Min(10000,a.UnmetHours+1);else a.UnmetHours=0;
            // Sustained extreme deprivation has real health consequences; existing roster observes death.
            if(a.HungerHours>=48)c.Damage(1);
            if(a.ThirstHours>=12)c.Damage(3);
            if(!c.Conscious){ClearPlan(a);continue;}
            if(a.Action==SurvivalAction.Relocate&&ContinueMigration(a,town,c))continue;
            if(a.Action!=SurvivalAction.None)
            {
                if(!will.ChooseSurvival(a.Id,hour)){ClearPlan(a);continue;}
                used.Add(a.Id);
                if(a.Action==SurvivalAction.Eat||a.Action==SurvivalAction.Drink)
                {
                    if(!bodies[a.Id].IsPresented)ConsumeAbstract(a,c);
                    else if(!CanConsumePersonal(a.Id))ClearPlan(a);
                    continue;
                }
                if(IsCarrier(a.Id)){ClearPlan(a);continue;}
                if(Reached(a)){if(TryAcquisition(a,town))ClearPlan(a);else FailPlan(a);}
                else if(!TrySurvivalTarget(a.Id,out _)||hour-a.PlanHour>=4){FailPlan(a);}
                else continue;
            }
            if(NeedFood(c)||NeedWater(c))
            {
                // An increasingly desperate resident may leave when no local remedy is available.
                if(a.UnmetHours>=48&&TryPlanMigration(a,town))continue;
                if(SelectSupply(a,town,c,local[town.Id]))continue;
                if(TryPlanMigration(a,town))continue;
            }
            if(WorkHour(hour)&&Duty(a.Id)&&!IsCarrier(a.Id)&&roster.JobOf(a.Id)!=null)
            {
                var life=bodies[a.Id].GetComponent<PopulationLife>();
                if(life!=null)
                {
                    if(bodies[a.Id].IsPresented)
                    {if(!life.IndustryWorking&&(life.Activity=="Work"||life.Activity=="Guard"))PayWork(a.Id,town.Id);}
                    else if(!assignments.ContainsKey(a.Id))
                    {
                        var target=life.AbstractDestination(hour%24,out var resting);
                        if(!resting&&HorizontalDistance(bodies[a.Id].transform.position,target)<=5)PayWork(a.Id,town.Id);
                    }
                }
            }
        }
    }
    void RecordDailyShortages(Town town,long day)
    {
        foreach(var s in roster.Sheets.Where(s=>s.Settlement==town.Id&&!roster.IsDead(s.StableId)&&!IsMigrating(s.StableId)))
        {
            var a=survival[s.StableId];var c=Condition(a.Id);if(c==null)continue;
            if(a.LastFoodDay<day-1&&c.Hunger>=60)town.FoodShortfall++;
            if(a.LastWaterDay<day-1&&c.Thirst>=60)town.WaterShortfall++;
        }
    }
    public bool PlayerGift(string id,Good good,Covenant.Inventory.InventoryModel player)
    {
        if(player==null||roster.IsDead(id)||!survival.TryGetValue(id,out var a)||IsAway(id)||
            (good!=Good.Food&&good!=Good.Fish&&good!=Good.Water)||Portions(a,good)>=PersonalCapacity)return false;
        if(!player.Remove("industry."+good,1))return false;
        AddPortion(a,good,1);FoodShared?.Invoke("CH001",id,good);return true;
    }
    public string SurvivalReport(string town)
    {
        var people=roster.Sheets.Where(s=>s.Settlement==town&&!roster.IsDead(s.StableId)).Select(s=>survival[s.StableId]).ToArray();
        return "personal food="+people.Sum(a=>a.Food)+" water="+people.Sum(a=>a.Water)+" hungry="+people.Count(a=>Condition(a.Id)?.Hunger>=70)+" thirsty="+people.Count(a=>Condition(a.Id)?.Thirst>=75)+" survival intents ["+string.Join(", ",people.GroupBy(a=>a.Action).Select(g=>g.Key+":"+g.Count()))+"]";
    }
    SurvivalAccount[] CaptureSurvival()=>survival.Values.OrderBy(a=>a.Id,StringComparer.Ordinal).ToArray();
    void ValidateSurvival(SurvivalAccount[] saved,Func<string,string> residence,HashSet<string> carriers)
    {
        if(saved==null)return; // legacy communal rations migrate to one-time starting inventories
        if(saved.Length!=survival.Count)throw new ArgumentException("Invalid survival roster");
        var ids=new HashSet<string>(StringComparer.Ordinal);
        foreach(var a in saved)
        {
            if(a==null||a.Id==null||!survival.ContainsKey(a.Id)||!ids.Add(a.Id)||a.Gold<0||a.Food<0||a.Food>PersonalCapacity||a.Water<0||a.Water>PersonalCapacity||
                a.HungerHours<0||a.ThirstHours<0||a.UnmetHours<0||a.PlanHour<0||a.RetryAfter<0||!Enum.IsDefined(typeof(SurvivalAction),a.FailedAction)||a.LastFoodDay< -1||a.LastWaterDay< -1||a.LastWageDay< -1||a.LastMeadDay< -1||
                a.LastReliefFoodDay< -1||a.LastReliefWaterDay< -1||!Enum.IsDefined(typeof(SurvivalAction),a.Action)||
                (a.Action!=SurvivalAction.None&&a.Good!=Good.Food&&a.Good!=Good.Fish&&a.Good!=Good.Water))throw new ArgumentException("Invalid survival account");
            if(a.Action==SurvivalAction.Relocate)
            {
                string origin=residence==null?roster.SheetOf(a.Id)?.Settlement:residence(a.Id);
                if(origin==null||a.Destination==null||!roads.TryGetValue(origin,out var links)||!links.Contains(a.Destination)||a.TravelHours<=0||carriers.Contains(a.Id))
                    throw new ArgumentException("Invalid survival journey");
            }
            else if(a.Departed||a.TravelHours!=0)throw new ArgumentException("Invalid survival travel state");
            if(a.Action==SurvivalAction.Share&&(a.Target==null||!survival.ContainsKey(a.Target)||a.Target==a.Id))throw new ArgumentException("Invalid sharing target");
            if(a.Action==SurvivalAction.Scavenge&&(a.Target==null||!stations.ContainsKey(a.Target)))throw new ArgumentException("Invalid foraging source");
        }
    }
    void RestoreSurvival(SurvivalAccount[] saved)
    {if(saved==null||saved.Length==0)return;survival.Clear();foreach(var a in saved)survival.Add(a.Id,a);}
}
