using System;
using System.Collections.Generic;
using System.Linq;

namespace Covenant.Industry
{
    public enum Good { Logs, RoughStone, Ore, Clay, Charcoal, Timber, Masonry, Iron, RoofCover, Slag, RawMarble, RawSlate, CopperOre, TinOre, GoldOre, Sand, Fiber, Grain, Fish, Water, Marble, Slate, Bronze, Gilt, Glass, Cloth, Brick, Mortar, Food, CeramicTile, Honey, Mead, Count }
    public enum RecipeId { Quarry, Mine, FellTree, Saw, Masonry, Charcoal, Smelt, Shingles, Tiles, QuarryMarble, QuarrySlate, Copper, Tin, Gold, Sand, Clay, HarvestFiber, HarvestGrain, Fish, DrawWater, CutMarble, CutSlate, CastBronze, Gilding, Glass, Weave, Brick, Mortar, Bake, FiredTile, HarvestHoney, BrewMead }
    [Serializable] public struct Quantity
    {
        public Good Good; public int Amount;
        public Quantity(Good kind,int n){Good=kind;Amount=n;}
    }
    [Serializable] public sealed class Stock
    {
        public const int Capacity=2048;
        public int[] Units=new int[(int)Good.Count];
        public int Total=>Units.Sum();
        public int Get(Good g)=>(int)g<Units.Length?Units[(int)g]:0;
        public void Expand(){if(Units.Length<(int)Good.Count)Array.Resize(ref Units,(int)Good.Count);}
        public bool Add(Good g,int n)
        {
            if(n<=0||n>Capacity-Total)return false;
            Expand();Units[(int)g]+=n;return true;
        }
        public bool Take(Good g,int n)
        {
            if(n<=0||Get(g)<n)return false;
            Units[(int)g]-=n;return true;
        }
        public bool Has(IEnumerable<Quantity> goods)=>goods.All(q=>Get(q.Good)>=q.Amount);
        public bool Consume(Quantity[] goods)
        {
            if(!Has(goods))return false;
            foreach(var q in goods)Take(q.Good,q.Amount);
            return true;
        }
        public void Validate()
        {
            if(Units==null||(Units.Length!=10&&Units.Length!=(int)Good.Honey&&Units.Length!=(int)Good.Count)||Units.Any(n=>n<0||n>Capacity)||Units.Sum()>Capacity)
                throw new ArgumentException("Invalid industrial stock");
        }
    }
    public sealed class Recipe
    {
        public RecipeId Id;public Good Output;public int Yield,Hours,DepositCost,Slag;
        public Quantity[] Inputs;
        public Recipe(RecipeId id,Good output,int yield,int hours,int deposit,params Quantity[] inputs)
        {Id=id;Output=output;Yield=yield;Hours=hours;DepositCost=deposit;Inputs=inputs;}
    }
    public static class Recipes
    {
        static Quantity Q(Good kind,int n)=>new Quantity(kind,n);
        public static Recipe Get(RecipeId id)
        {
            switch(id)
            {
                case RecipeId.Quarry:return new Recipe(id,Good.RoughStone,8,2,8);
                case RecipeId.Mine:return new Recipe(id,Good.Ore,6,3,6);
                case RecipeId.FellTree:return new Recipe(id,Good.Logs,6,3,6);
                case RecipeId.Saw:return new Recipe(id,Good.Timber,6,3,0,Q(Good.Logs,3));
                case RecipeId.Masonry:return new Recipe(id,Good.Masonry,6,3,0,Q(Good.RoughStone,8));
                case RecipeId.Charcoal:return new Recipe(id,Good.Charcoal,4,3,0,Q(Good.Logs,3));
                case RecipeId.Smelt:return new Recipe(id,Good.Iron,3,4,0,Q(Good.Ore,6),Q(Good.Charcoal,4)){Slag=2};
                case RecipeId.Shingles:return new Recipe(id,Good.RoofCover,8,3,0,Q(Good.Timber,3));
                case RecipeId.Tiles:return new Recipe(id,Good.RoofCover,10,4,0,Q(Good.Clay,8),Q(Good.Charcoal,2));
                case RecipeId.QuarryMarble:return new Recipe(id,Good.RawMarble,8,3,8);
                case RecipeId.QuarrySlate:return new Recipe(id,Good.RawSlate,12,3,12);
                case RecipeId.Copper:return new Recipe(id,Good.CopperOre,8,3,8);
                case RecipeId.Tin:return new Recipe(id,Good.TinOre,6,3,6);
                case RecipeId.Gold:return new Recipe(id,Good.GoldOre,4,4,4);
                case RecipeId.Sand:return new Recipe(id,Good.Sand,12,2,12);
                case RecipeId.Clay:return new Recipe(id,Good.Clay,12,2,12);
                case RecipeId.HarvestFiber:return new Recipe(id,Good.Fiber,16,3,16);
                case RecipeId.HarvestGrain:return new Recipe(id,Good.Grain,48,3,48);
                case RecipeId.Fish:return new Recipe(id,Good.Fish,24,2,24);
                case RecipeId.DrawWater:return new Recipe(id,Good.Water,64,1,64);
                case RecipeId.CutMarble:return new Recipe(id,Good.Marble,6,3,0,Q(Good.RawMarble,8));
                case RecipeId.CutSlate:return new Recipe(id,Good.Slate,12,3,0,Q(Good.RawSlate,12));
                case RecipeId.CastBronze:return new Recipe(id,Good.Bronze,8,4,0,Q(Good.CopperOre,8),Q(Good.TinOre,2),Q(Good.Charcoal,3)){Slag=2};
                case RecipeId.Gilding:return new Recipe(id,Good.Gilt,4,4,0,Q(Good.GoldOre,4),Q(Good.Charcoal,2));
                case RecipeId.Glass:return new Recipe(id,Good.Glass,12,3,0,Q(Good.Sand,12),Q(Good.Charcoal,2));
                case RecipeId.Weave:return new Recipe(id,Good.Cloth,12,3,0,Q(Good.Fiber,16));
                case RecipeId.Brick:return new Recipe(id,Good.Brick,12,3,0,Q(Good.Clay,12),Q(Good.Charcoal,2));
                case RecipeId.Mortar:return new Recipe(id,Good.Mortar,12,2,0,Q(Good.RoughStone,8),Q(Good.Water,4));
                case RecipeId.FiredTile:return new Recipe(id,Good.CeramicTile,10,4,0,Q(Good.Clay,8),Q(Good.Charcoal,2));
                case RecipeId.HarvestHoney:return new Recipe(id,Good.Honey,12,2,12);
                case RecipeId.BrewMead:return new Recipe(id,Good.Mead,12,12,0,Q(Good.Honey,6),Q(Good.Water,12));
                case RecipeId.Bake:return new Recipe(id,Good.Food,48,2,0,Q(Good.Grain,24),Q(Good.Charcoal,2),Q(Good.Water,4));
                default:throw new ArgumentException("Unknown recipe");
            }
        }
    }
    [Serializable] public sealed class Facility
    {
        public string Id,Town;
        public int Condition=100,Deposit,InitialDeposit;
        public long LastRegenDay=-1;
        public bool Active;
        public RecipeId Order;
        public int Labor;
        public long Batches;
        public RecipeId[] Allowed;
        public bool CanStart(RecipeId recipe,Stock stock)
        {
            if(Active||Condition<20||!Allowed.Contains(recipe))return false;
            var r=Recipes.Get(recipe);
            return Deposit>=r.DepositCost&&stock.Has(r.Inputs);
        }
        public bool Start(RecipeId recipe,Stock stock)
        {
            if(!CanStart(recipe,stock))return false;
            var r=Recipes.Get(recipe);
            stock.Consume(r.Inputs);Deposit-=r.DepositCost;
            Order=recipe;Active=true;Labor=0;return true;
        }
        // Half-hour units allow a worn workstation to remain productive at reduced efficiency.
        // Never charge inputs again during interruption or reload.
        public bool Work(Stock stock,int effort)
        {
            if(!Active||effort<=0||Condition<20)return false;
            var r=Recipes.Get(Order);
            int effective=Math.Min(4,effort);if(Condition<60)effective=Math.Max(1,effective/2);
            Labor=Math.Min(r.Hours*2,Labor+effective);
            if(Labor<r.Hours*2||stock.Total+r.Yield+r.Slag>Stock.Capacity)return false;
            if(!stock.Add(r.Output,r.Yield))throw new InvalidOperationException("Output capacity changed");
            if(r.Slag>0&&!stock.Add(Good.Slag,r.Slag))throw new InvalidOperationException("Waste capacity changed");
            Active=false;Labor=0;Condition=Math.Max(0,Condition-3);Batches++;return true;
        }
        public bool Repair(Stock stock)
        {
            if(Condition>=85)return false;
            if(!stock.Consume(new[]{new Quantity(Good.Timber,1),new Quantity(Good.Iron,1)}))return false;
            Condition=Math.Min(100,Condition+30);return true;
        }
        public void Validate()
        {
            if(string.IsNullOrEmpty(Id)||string.IsNullOrEmpty(Town)||Allowed==null||Allowed.Length==0||
                Allowed.Distinct().Count()!=Allowed.Length||Condition<0||Condition>100||InitialDeposit<0||
                Deposit<0||Deposit>InitialDeposit||Batches<0||
                (Active?(!Allowed.Contains(Order)||Labor<0||Labor>Recipes.Get(Order).Hours*2):Labor!=0))
                throw new ArgumentException("Invalid facility");
            foreach(var id in Allowed)Recipes.Get(id);
        }
    }

    [Serializable] public sealed class Cargo
    {
        public string Id,Origin,Destination,Carrier;
        public Good Good;
        public int Amount,HoursRemaining,TotalHours;
        public bool Returning,Departed;
        public string[] Route;
        public const int CarryCapacity=24;
        public bool Advance(bool carrierWorking,Stock destination)
        {
            if(!Departed||!carrierWorking)return false;
            if(HoursRemaining>0)HoursRemaining--;
            if(HoursRemaining!=0)return false;
            if(Returning)return true; // caller removes completed round-trip
            if(!destination.Add(Good,Amount))return false;
            Amount=0;Returning=true;HoursRemaining=TotalHours;
            return false; // delivered exactly once; carrier still has to return home
        }
        public void Validate()
        {
            if(string.IsNullOrEmpty(Id)||string.IsNullOrEmpty(Carrier)||string.IsNullOrEmpty(Origin)||
                string.IsNullOrEmpty(Destination)||Origin==Destination||(int)Good<0||(int)Good>=(int)Covenant.Industry.Good.Count||
                (Returning?Amount!=0:Amount<=0||Amount>CarryCapacity)||TotalHours<=0||HoursRemaining<0||HoursRemaining>TotalHours||
                (!Departed&&(Returning||HoursRemaining!=TotalHours))||Route==null||Route.Length<2||Route[0]!=Origin||Route[Route.Length-1]!=Destination)
                throw new ArgumentException("Invalid industry cargo");
        }
    }
}
