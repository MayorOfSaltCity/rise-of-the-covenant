using NUnit.Framework;
using UnityEngine;
using Covenant.Industry;

public sealed class IndustryTests
{
    static Facility Mill()=>new Facility{Id="mill",Town="town",Allowed=new[]{RecipeId.Saw}};
    [Test] public void OrdersReserveInputsOnlyOnceAndSurviveReload()
    {
        var stock=new Stock();stock.Add(Good.Logs,3);
        var mill=Mill();
        Assert.IsTrue(mill.Start(RecipeId.Saw,stock));Assert.AreEqual(0,stock.Get(Good.Logs));
        Assert.IsFalse(mill.Start(RecipeId.Saw,stock));Assert.IsFalse(mill.Work(stock,2));
        var restored=JsonUtility.FromJson<Facility>(JsonUtility.ToJson(mill));restored.Validate();
        Assert.IsFalse(restored.Work(stock,2));Assert.IsTrue(restored.Work(stock,2));
        Assert.AreEqual(6,stock.Get(Good.Timber));Assert.AreEqual(0,stock.Get(Good.Logs));
        Assert.IsFalse(restored.Work(stock,2));
    }
    [Test] public void FiniteDepositCannotBeExtractedTwice()
    {
        var mine=new Facility{Id="mine",Town="town",Allowed=new[]{RecipeId.Quarry},Deposit=8,InitialDeposit=8};
        var stock=new Stock();
        Assert.IsTrue(mine.Start(RecipeId.Quarry,stock));Assert.AreEqual(0,mine.Deposit);
        Assert.IsFalse(mine.Work(stock,2));Assert.IsTrue(mine.Work(stock,2));
        Assert.AreEqual(8,stock.Get(Good.RoughStone));Assert.IsFalse(mine.Start(RecipeId.Quarry,stock));
    }
    [Test] public void StalledCargoCannotAppearAtDestination()
    {
        var destination=new Stock();
        var trip=new Cargo{Id="cargo:1",Origin="a",Destination="b",Carrier="npc",Good=Good.Masonry,Amount=6,HoursRemaining=2,TotalHours=2,Departed=true,Route=new[]{"a","b"}};
        trip.Validate();Assert.IsFalse(trip.Advance(false,destination));Assert.AreEqual(2,trip.HoursRemaining);
        Assert.IsFalse(trip.Advance(true,destination));Assert.AreEqual(0,destination.Get(Good.Masonry));
        Assert.IsFalse(trip.Advance(true,destination));Assert.AreEqual(6,destination.Get(Good.Masonry));
        Assert.IsTrue(trip.Returning);Assert.AreEqual(0,trip.Amount);
        Assert.IsFalse(trip.Advance(true,destination));Assert.IsTrue(trip.Advance(true,destination));
        Assert.AreEqual(6,destination.Get(Good.Masonry));
    }
    [Test] public void PendingDepartureDoesNotConsumeTravelHours()
    {
        var destination=new Stock();
        var trip=new Cargo{Id="cargo:2",Origin="a",Destination="b",Carrier="npc",Good=Good.Logs,Amount=3,HoursRemaining=1,TotalHours=1,Route=new[]{"a","b"}};
        trip.Validate();Assert.IsFalse(trip.Advance(true,destination));Assert.AreEqual(1,trip.HoursRemaining);
        Assert.AreEqual(0,destination.Get(Good.Logs));
    }
    [Test] public void FailedEquipmentRequiresActualRepairStock()
    {
        var mill=Mill();mill.Condition=10;
        var stock=new Stock();stock.Add(Good.Logs,3);
        Assert.IsFalse(mill.Start(RecipeId.Saw,stock));Assert.IsFalse(mill.Repair(stock));
        stock.Add(Good.Timber,1);stock.Add(Good.Iron,1);
        Assert.IsTrue(mill.Repair(stock));Assert.AreEqual(40,mill.Condition);
        Assert.AreEqual(0,stock.Get(Good.Timber));Assert.AreEqual(0,stock.Get(Good.Iron));
        Assert.IsTrue(mill.Start(RecipeId.Saw,stock));
    }
    [Test] public void OrderWaitsForOutputCapacity()
    {
        var mill=Mill();var stock=new Stock();stock.Add(Good.Logs,3);Assert.IsTrue(mill.Start(RecipeId.Saw,stock));
        stock.Add(Good.Clay,Stock.Capacity);
        mill.Work(stock,2);mill.Work(stock,2);Assert.IsFalse(mill.Work(stock,2));
        Assert.IsTrue(mill.Active);Assert.AreEqual(0,stock.Get(Good.Timber));
        stock.Take(Good.Clay,6);Assert.IsTrue(mill.Work(stock,2));Assert.AreEqual(6,stock.Get(Good.Timber));
    }
}
