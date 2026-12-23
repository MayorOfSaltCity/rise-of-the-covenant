using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object=UnityEngine.Object;

// The production population is in Assembly-CSharp because it uses the locally restored UMA package.
public sealed class PlayableWorldSmokeTests
{
    static object Property(object source,string name)=>source.GetType().GetProperty(name).GetValue(source);
    static object Call(object source,string name,params object[] args)=>source.GetType().GetMethod(name).Invoke(source,args);
    [UnityTest] public IEnumerator RealWorldBootstrapsPlayerAndConservesMarketStocksAndGold()
    {
        var load=SceneManager.LoadSceneAsync("GameWorld",LoadSceneMode.Single);Assert.NotNull(load);yield return load;
        yield return null;
        var player=GameObject.FindGameObjectWithTag("Player");Assert.NotNull(player);
        var behaviours=player.GetComponents<MonoBehaviour>();
        foreach(string name in new[]{"IrenPlayer","PlayerWorldInteraction","AttackController","CombatDodge","InventoryOwner","InventoryConsumable"})
            Assert.IsTrue(behaviours.Any(b=>b!=null&&b.GetType().Name==name),name+" missing");
        var owner=behaviours.Single(b=>b.GetType().Name=="InventoryOwner");
        var inventory=Property(owner,"Inventory");Assert.NotNull(inventory);
        var streamer=Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None).First(b=>b.GetType().Name=="PopulationStreamer");
        var industry=Property(streamer,"Industry");Assert.NotNull(industry);
        var contracts=Property(streamer,"Contracts");
        Assert.Greater(((Array)Property(contracts,"Definitions")).Length,0,"No settlement work registered");
        Assert.IsTrue(Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include,FindObjectsSortMode.None).Any(b=>b.GetType().Name=="NpcConversationEndpoint"));
        Assert.IsTrue(Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None).Any(b=>b.GetType().Name=="QuestWorldClock"));
        string town="C01 Ember hearth-clans/Hearthspire (Ember city)";
        Type goodType=industry.GetType().GetMethod("MarketAvailable").GetParameters()[1].ParameterType;
        object food=Enum.Parse(goodType,"Food");
        int available=(int)Call(industry,"MarketAvailable",town,food);
        Assert.Greater(available,0,"Opening food stock must exceed one day's reserved rations.");
        int stock=(int)Call(industry,"QuantityAt",town,food);
        long treasury=(long)Call(industry,"TreasuryAt",town);
        long gold=(long)Property(inventory,"Gold");
        int itemCount=(int)Call(inventory,"Quantity","industry:Food");
        int price=(int)Call(industry,"Quote",town,food,true);
        Assert.IsTrue((bool)Call(industry,"Exchange",town,food,inventory,true));
        Assert.AreEqual(stock-1,Call(industry,"QuantityAt",town,food));
        Assert.AreEqual(itemCount+1,Call(inventory,"Quantity","industry:Food"));
        Assert.AreEqual(gold-price,Property(inventory,"Gold"));
        Assert.AreEqual(treasury+price,Call(industry,"TreasuryAt",town));
        Assert.IsTrue((bool)Call(industry,"Exchange",town,food,inventory,false));
        Assert.AreEqual(stock,Call(industry,"QuantityAt",town,food));
        Assert.AreEqual(itemCount,Call(inventory,"Quantity","industry:Food"));
        Assert.AreEqual(treasury+gold,(long)Call(industry,"TreasuryAt",town)+(long)Property(inventory,"Gold"));
    }
}
