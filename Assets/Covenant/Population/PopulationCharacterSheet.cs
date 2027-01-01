using System;

/// <summary>Authored biography and permanent identity. A job is a separate roster assignment.</summary>
public enum PopulationOccupation { None, Smith, Miner, Farmer, Fisher, Merchant, Guard, Repairer, DockWorker, Clerk, Priest, Healer, Steward, Courier, Scout, Engineer, Navigator, Bandit, CityWatch, Soldier, CivicOfficial }

public sealed class PopulationCharacterSheet
{
    public string StableId { get; }
    public string CanonId { get; }
    public string Name { get; }
    public string Biography { get; }
    public string AuthoredSettlement { get; }
    public string Settlement { get; internal set; }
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
        StableId=stableId; CanonId=canonId; Name=name; Biography=biography; AuthoredSettlement=settlement; Settlement=settlement;
        HomeLandmark=landmark; Female=female; StoryProtected=storyProtected;
        InitialOccupation=initial; LocalTrade=localTrade; InitialWorkLandmark=initialWorkLandmark??landmark;InitialWorkStationIndex=initialWorkStationIndex;
    }

    // A local resident may apprentice in that settlement's established trade.
    // This is eligibility, not an invented mastery level. Named story characters are never auto-recast.
    public bool CanTake(PopulationOccupation occupation) =>
        occupation != PopulationOccupation.None &&
        (occupation == InitialOccupation || (!StoryProtected && occupation == LocalTrade && occupation != PopulationOccupation.Bandit));

    public bool CanAutoTake(PopulationOccupation occupation) =>
        !StoryProtected && CanTake(occupation) && occupation != PopulationOccupation.Bandit && !PopulationMilitaryPolicy.IsService(occupation);
}



/// <summary>Initial density policy, never a respawn or forced-recruitment rule.</summary>
public static class PopulationMilitaryPolicy
{
    public const int PersonnelPerCivilian=2;
    public static PopulationOccupation ServiceRole(string settlement)
    {
        switch(settlement)
        {
            case "C01 Ember hearth-clans/Hearthspire (Ember city)": return PopulationOccupation.CityWatch;
            case "C04 Highland dominion/Celestial capital":
            case "C04 Highland dominion/Border court town": return PopulationOccupation.Soldier;
            default: return PopulationOccupation.None;
        }
    }
    public static bool IsService(PopulationOccupation role)=>role==PopulationOccupation.CityWatch||role==PopulationOccupation.Soldier;
    public static int AdditionalPersonnel(int civilians,int serving)
    {
        if(civilians<0||serving<0)throw new ArgumentOutOfRangeException();
        return Math.Max(0,checked(civilians*PersonnelPerCivilian)-serving);
    }
}
public enum PopulationServiceExit { Discharged, Retired, Deserted }
public enum PopulationServiceStatus { NeverServed, Active, Discharged, Retired, Deserted, Deceased }
