using System;
using System.Collections.Generic;

/// <summary>Role modules describe a task and acceptable world station independently of who holds the job.
/// Add a new profile or replace its task without changing any character sheet or historical identity.</summary>
public sealed class PopulationOccupationProfile
{
    public string[] Stations { get; }
    public PopulationMotionTask Task { get; }
    public string[] TaskStations { get; }
    public bool Patrol { get; }
    public PopulationOccupationProfile(string[] stations,PopulationMotionTask task=PopulationMotionTask.None,
        string[] taskStations=null,bool patrol=false)
    {Stations=stations;Task=task;TaskStations=taskStations??stations;Patrol=patrol;}

    public PopulationMotionTask At(string landmark)
    {
        if(string.IsNullOrWhiteSpace(landmark))return PopulationMotionTask.None;
        foreach(var term in TaskStations)
            if(landmark.IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0)return Task;
        return PopulationMotionTask.None;
    }
}
public static class PopulationOccupationProfiles
{
    static readonly PopulationOccupationProfile none=new PopulationOccupationProfile(Array.Empty<string>());
    static readonly Dictionary<PopulationOccupation,PopulationOccupationProfile> profiles=new Dictionary<PopulationOccupation,PopulationOccupationProfile>
    {
        // Ground repair is a temporary forge-yard task, never passed off as anvil forging.
        {PopulationOccupation.Smith,new PopulationOccupationProfile(new[]{"forgestall","forge stall","smith","forge","arsenal"},PopulationMotionTask.GroundRepair)},
        {PopulationOccupation.Miner,new PopulationOccupationProfile(new[]{"mine","ore","smelter"},PopulationMotionTask.Mining,new[]{"mine","ore"})},
        {PopulationOccupation.Farmer,new PopulationOccupationProfile(new[]{"farm","field","mill"},PopulationMotionTask.Plowing,new[]{"farm","field"})},
        {PopulationOccupation.Fisher,new PopulationOccupationProfile(new[]{"pier","dock","shore","harbour","fishing"},PopulationMotionTask.Fishing,new[]{"pier","dock","shore","harbour"})},
        {PopulationOccupation.Merchant,new PopulationOccupationProfile(new[]{"marketstall","market stall","stall","market","warehouse","well"},PopulationMotionTask.Observe)},
        {PopulationOccupation.CityWatch,new PopulationOccupationProfile(new[]{"gate","watchtower","guard","detention","market"},PopulationMotionTask.Observe,patrol:true)},
        {PopulationOccupation.Soldier,new PopulationOccupationProfile(new[]{"gate","watchtower","garrison","academy","arsenal","fort","court"},PopulationMotionTask.Observe,patrol:true)},
        {PopulationOccupation.Guard,new PopulationOccupationProfile(new[]{"gate","watchtower","guard"},PopulationMotionTask.Observe,patrol:true)},
        {PopulationOccupation.Bandit,new PopulationOccupationProfile(new[]{"gate","watchtower","guard"},PopulationMotionTask.Observe,patrol:true)},
        {PopulationOccupation.Scout,new PopulationOccupationProfile(new[]{"gate","watchtower","guard","mine head"},PopulationMotionTask.Observe)},
        {PopulationOccupation.DockWorker,new PopulationOccupationProfile(new[]{"dock","pier","warehouse"},PopulationMotionTask.Observe)},
        {PopulationOccupation.Repairer,new PopulationOccupationProfile(new[]{"forge","workshop","repair","arsenal","mill","signal"},PopulationMotionTask.GroundRepair,new[]{"repair","forge","mill"})},
        {PopulationOccupation.Engineer,new PopulationOccupationProfile(new[]{"arsenal","workshop"},PopulationMotionTask.GroundRepair)},
        {PopulationOccupation.CivicOfficial,new PopulationOccupationProfile(new[]{"council","hall","court","archive","records"},PopulationMotionTask.Observe)},
        {PopulationOccupation.Steward,new PopulationOccupationProfile(new[]{"archive","hall","court","well"})},
        {PopulationOccupation.Clerk,new PopulationOccupationProfile(new[]{"archive","hall","court","records","library"})},
        {PopulationOccupation.Priest,new PopulationOccupationProfile(new[]{"temple","shrine","monastery"})},
        {PopulationOccupation.Healer,new PopulationOccupationProfile(new[]{"herb","garden","refuge","hall","shrine"},PopulationMotionTask.Gather,new[]{"herb","garden"})},
        {PopulationOccupation.Courier,new PopulationOccupationProfile(new[]{"gate","market","hall"},PopulationMotionTask.Observe)},
        {PopulationOccupation.Navigator,new PopulationOccupationProfile(new[]{"lighthouse","dock","harbour"},PopulationMotionTask.Observe)}
    };
    public static PopulationOccupationProfile For(PopulationOccupation role)=>profiles.TryGetValue(role,out var value)?value:none;
}
