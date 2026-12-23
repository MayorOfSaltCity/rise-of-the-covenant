using System;
using System.Collections.Generic;
using System.Linq;
using Covenant.Industry;
using Covenant.Inventory;
using Covenant.Quests;
using UnityEngine;

/// <summary>Non-canon supply work derived from an existing worker and their settlement's shortage.</summary>
public sealed class RuntimeSupplyContracts : IDisposable
{
    public sealed class Contract
    {
        public string Town; public Good Good; public QuestDefinition Definition;
        public int Quantity=3; public long Reward;
    }
    readonly Dictionary<string,Contract> contracts=new(StringComparer.Ordinal);
    readonly SettlementIndustry industry;
    public RuntimeSupplyContracts(PopulationRoster roster,SettlementIndustry industry)
    {
        this.industry=industry;
        foreach(var sheet in roster.Sheets)
        {
            var role=sheet.InitialOccupation!=PopulationOccupation.None?sheet.InitialOccupation:sheet.LocalTrade;
            if(!CanTrade(role)||!industry.HasMarket(sheet.Settlement))continue;
            Good good=role==PopulationOccupation.Smith||role==PopulationOccupation.Repairer||role==PopulationOccupation.Engineer?Good.Timber:Good.Food;
            var c=new Contract{Town=sheet.Settlement,Good=good,Reward=3L*(SettlementIndustry.BasePrice(good)+1)};
            var d=ScriptableObject.CreateInstance<QuestDefinition>();
            d.Id="supply:"+sheet.StableId+":"+good;d.GiverId=sheet.StableId;
            d.Title="Supply "+good;d.Description="Deliver three units of "+good+" to the settlement warehouse through "+sheet.Name+".";
            d.Objectives=new[]{new QuestObjective{Id="delivery",Target=d.Id,Kind=ObjectiveKind.Interact,Count=1}};
            d.Outcomes=new[]{new QuestOutcome{Id="delivered",Gold=c.Reward}};
            c.Definition=d;contracts.Add(d.Id,c);
        }
    }
    public static bool CanTrade(PopulationOccupation role)=>role==PopulationOccupation.Merchant||role==PopulationOccupation.Smith||role==PopulationOccupation.Steward||
        role==PopulationOccupation.Repairer||role==PopulationOccupation.Engineer||role==PopulationOccupation.Farmer||role==PopulationOccupation.Fisher||
        role==PopulationOccupation.Miner||role==PopulationOccupation.DockWorker;
    public QuestDefinition[] Definitions=>contracts.Values.Select(c=>c.Definition).ToArray();
    public Contract For(string id)=>contracts.TryGetValue(id,out var c)?c:null;
    public bool Available(Contract c)=>c!=null&&industry.NeedsSupply(c.Town,c.Good)&&industry.TreasuryAt(c.Town)>=c.Reward;
    public bool Deliver(Contract c,string giver,QuestJournal journal,InventoryModel inventory)
    {
        if(c==null||journal==null||giver!=c.Definition.GiverId)return false;
        var id=c.Definition.Id;var status=journal.Status(id);
        if(status!=QuestStatus.Active&&status!=QuestStatus.Ready)return false;
        return industry.FulfilSupply(c.Town,c.Good,c.Quantity,c.Reward,inventory,()=>{
            if(journal.Status(id)==QuestStatus.Active)journal.Report("supply-delivery:"+id,ObjectiveKind.Interact,id);
            return journal.Complete(id,giver,"delivered",inventory);
        });
    }
    public void Dispose(){foreach(var c in contracts.Values)if(c.Definition!=null)UnityEngine.Object.Destroy(c.Definition);contracts.Clear();}
}
