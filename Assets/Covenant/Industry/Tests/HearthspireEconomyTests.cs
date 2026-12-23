using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Covenant.Industry;

public sealed class HearthspireEconomyTests
{
    [Serializable] class MaterialBill { public Good Kind; public int Amount; }
    [Serializable] class AssetBill { public string Prefab; public int Count; public MaterialBill[] Goods; }
    [Serializable] class CityBill { public int StructureCount; public AssetBill[] Archetypes; public AssetBill Infrastructure; }

    [Test] public void EveryMeasuredCityMaterialCanBeProducedFromRawDeposits()
    {
        var source=Resources.Load<TextAsset>("HearthspireFabric");
        Assert.IsNotNull(source);
        var bill=JsonUtility.FromJson<CityBill>(source.text);
        Assert.AreEqual(279,bill.Archetypes.Sum(x=>x.Count));
        Assert.AreEqual(27,bill.Archetypes.Length);
        var capital=bill.Archetypes.Concat(new[]{bill.Infrastructure}).ToArray();
        var available=new Dictionary<Good,int>();
        var extracted=new Dictionary<Good,int>();
        int hours=0,finished=0;
        var recipes=Enum.GetValues(typeof(RecipeId)).Cast<RecipeId>().Select(Recipes.Get).ToArray();
        int Get(Dictionary<Good,int> inventory,Good good)=>inventory.TryGetValue(good,out var n)?n:0;
        void Produce(Good good,int amount,int depth)
        {
            Assert.Less(depth,15,"Recipe cycle");
            int deficit=amount-Get(available,good);if(deficit<=0)return;
            var recipe=recipes.First(r=>r.Output==good);
            while(Get(available,good)<amount)
            {
                var inputs=new Stock();
                foreach(var q in recipe.Inputs)
                {
                    Produce(q.Good,q.Amount,depth+1);
                    available[q.Good]-=q.Amount;Assert.IsTrue(inputs.Add(q.Good,q.Amount));
                }
                var facility=new Facility{Id="audit",Town="audit",Allowed=new[]{recipe.Id},Deposit=recipe.DepositCost,InitialDeposit=recipe.DepositCost};
                Assert.IsTrue(facility.Start(recipe.Id,inputs));
                bool completed=false;
                for(int i=0;i<recipe.Hours;i++){completed=facility.Work(inputs,2);hours++;}
                Assert.IsTrue(completed);Assert.AreEqual(recipe.Yield,inputs.Get(good));
                available[good]=Get(available,good)+inputs.Get(good);
                if(recipe.DepositCost>0)extracted[good]=Get(extracted,good)+recipe.DepositCost;
            }
        }
        // Consume the measured bill rather than merely checking that recipe names exist.
        foreach(var asset in capital)
        for(int i=0;i<asset.Count;i++)
        foreach(var q in asset.Goods)
        {
            Produce(q.Kind,q.Amount,0);available[q.Kind]-=q.Amount;finished+=q.Amount;
        }
        Assert.AreEqual(23399,finished);
        Assert.Greater(hours,17000);
        Assert.Greater(extracted[Good.RoughStone],13000);
        Assert.Greater(extracted[Good.RawSlate],4000);
        Assert.Greater(extracted[Good.Logs],3000);
        Assert.IsTrue(available.Values.All(v=>v>=0));
        TestContext.WriteLine("Produced "+finished+" finished units in "+hours+" baseline production hours; actual routing, wear and workers are not included in this isolated proof.");
    }
    [Test] public void LegacyWarehouseExpandsWithoutInventingStock()
    {
        var store=new Stock{Units=new int[10]};store.Units[(int)Good.Timber]=7;
        store.Validate();store.Expand();Assert.AreEqual(7,store.Total);
        Assert.AreEqual(0,store.Get(Good.Marble));Assert.IsTrue(store.Add(Good.Marble,2));store.Validate();
    }
}
