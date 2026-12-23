using System;
using UnityEngine;
using UMA.CharacterSystem;

/// <summary>Authored biography and permanent identity. A job is a separate roster assignment.</summary>
public enum PopulationOccupation { None, Smith, Miner, Farmer, Fisher, Merchant, Guard, Repairer, DockWorker, Clerk, Priest, Healer, Steward, Courier, Scout, Engineer, Navigator, Bandit }

public sealed class PopulationCharacterSheet
{
    public string StableId { get; }
    public string CanonId { get; }
    public string Name { get; }
    public string Biography { get; }
    public string Settlement { get; }
    public string HomeLandmark { get; }
    public string InitialWorkLandmark { get; }
    public int InitialWorkStationIndex { get; }
    public bool Female { get; }
    public bool StoryProtected { get; }
    public PopulationOccupation InitialOccupation { get; }
    public PopulationOccupation LocalTrade { get; }

    public PopulationCharacterSheet(string stableId, string canonId, string name, string biography,
        string settlement, string landmark, bool female, bool storyProtected,
        PopulationOccupation initial, PopulationOccupation localTrade, string initialWorkLandmark=null, int initialWorkStationIndex=-1)
    {
        if (string.IsNullOrWhiteSpace(stableId)) throw new ArgumentException("Missing stable character ID");
        StableId=stableId; CanonId=canonId; Name=name; Biography=biography; Settlement=settlement;
        HomeLandmark=landmark; Female=female; StoryProtected=storyProtected;
        InitialOccupation=initial; LocalTrade=localTrade; InitialWorkLandmark=initialWorkLandmark??landmark;InitialWorkStationIndex=initialWorkStationIndex;
    }

    // A local resident may apprentice in that settlement's established trade.
    // This is eligibility, not an invented mastery level. Named story characters are never auto-recast.
    public bool CanTake(PopulationOccupation occupation) =>
        occupation != PopulationOccupation.None &&
        (occupation == InitialOccupation || (!StoryProtected && occupation == LocalTrade && occupation != PopulationOccupation.Bandit));

    public bool CanAutoTake(PopulationOccupation occupation) =>
        !StoryProtected && CanTake(occupation) && occupation != PopulationOccupation.Bandit;
}

public sealed class PopulationSheetCatalog
{
    [Serializable] sealed class Catalog { public Named[] named; public Settlement[] settlements; }
    [Serializable] sealed class Named
    {
        public string id, biography, settlement, landmark, occupation;
        public int bodies;
    }
    [Serializable] sealed class Settlement
    {
        public string path, occupation;
        public int civilians, citizens;
    }
    readonly Catalog catalog;
    readonly Transform world;

    public PopulationSheetCatalog()
    {
        var root=GameObject.Find("Trivium World");world=root==null?null:root.transform;
        var text=Resources.Load<TextAsset>("PopulationCharacterSheets");
        if(text==null) throw new InvalidOperationException("PopulationCharacterSheets resource missing");
        catalog=JsonUtility.FromJson<Catalog>(text.text);
        if(catalog==null || catalog.named==null || catalog.settlements==null)
            throw new InvalidOperationException("Invalid population character sheets");
    }

    static PopulationOccupation Parse(string value) =>
        Enum.TryParse(value, out PopulationOccupation occupation) ? occupation : PopulationOccupation.None;

    public PopulationCharacterSheet Resolve(PopulationMember member)
    {
        var avatar=member.GetComponent<DynamicCharacterAvatar>();
        bool female=avatar!=null && avatar.activeRace.name=="HumanFemale";
        string label=string.IsNullOrWhiteSpace(member.DisplayName) ? member.name : member.DisplayName;
        if(!string.IsNullOrEmpty(member.Id))
        {
            var named=Array.Find(catalog.named,x=>x.id==member.Id);
            // Group entries share canon identity, not individual memory/occupation identity.
            if(named==null)
                return new PopulationCharacterSheet(member.Id+":"+member.name,member.Id,label,"Uncatalogued story character",
                    member.SettlementPath,member.Landmark,female,true,PopulationOccupation.None,PopulationOccupation.None);
            var stable=named.bodies>1 ? member.Id+":"+member.name : member.Id;
            var siteRoot=world==null?null:world.Find(named.settlement);
            var namedStation=PopulationWorkplaces.Find(siteRoot,member.transform.position,named.landmark);
            return new PopulationCharacterSheet(stable,member.Id,label,named.biography,named.settlement,
                named.landmark,female,true,Parse(named.occupation),PopulationOccupation.None,
                namedStation==null?named.landmark:namedStation.name,namedStation==null?-1:namedStation.GetSiblingIndex());
        }

        string group=member.transform.parent.name;
        string stableId="resident:"+group+"/"+member.name;
        var site=Array.Find(catalog.settlements,x=>x.path.Replace('/',' ')==group);
        if(member.name.StartsWith("Bandit ",StringComparison.Ordinal))
        {
            string banditSite=group.StartsWith("Bandits near ",StringComparison.Ordinal) ? group.Substring(13) : group;
            if(world!=null)foreach(Transform civilisation in world)foreach(Transform settlement in civilisation)
                if(civilisation.name+" "+settlement.name==banditSite)banditSite=civilisation.name+"/"+settlement.name;
            return new PopulationCharacterSheet(stableId,"",label,"Bandit",banditSite,"",female,true,
                PopulationOccupation.Bandit,PopulationOccupation.None);
        }
        if(site==null)
            return new PopulationCharacterSheet(stableId,"",label,"Resident",member.SettlementPath,"",female,false,
                PopulationOccupation.None,PopulationOccupation.None);
        var trade=Parse(site.occupation);
        // Reconstruct the explicit placement rule from CovenantPopulation.Background for the legacy scene.
        // Newly generated identities expose the same household/occupation assignment independent of outfit.
        int index=-1;
        var words=member.name.Split(' ');
        if(words.Length>1 && int.TryParse(words[words.Length-1],out int number)) index=number-1;
        bool citizen=member.name.StartsWith("Citizen ",StringComparison.Ordinal);
        bool initiallyWorking=index>=0 && (citizen ? index%2==0 : index%3==0);
        var initial=initiallyWorking?trade:PopulationOccupation.None;
        var settlementRoot=world==null?null:world.Find(site.path);
        var station=PopulationWorkplaces.Find(settlementRoot,initial,member.transform.position);
        return new PopulationCharacterSheet(stableId,"",label,citizen?"Citizen":"Civilian",site.path,"",female,false,
            initial,trade,station==null?"":station.name,station==null?-1:station.GetSiblingIndex());
    }
}
