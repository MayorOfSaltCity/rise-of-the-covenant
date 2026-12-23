using System.Text.Json;
using Covenant.WorldMemory;

internal static class PopulationRosterSpecs
{
    public static void Run()
    {
        static void Check(bool ok, string why){ if(!ok)throw new Exception("Population roster: "+why); }
        static PopulationCharacterSheet Person(string id,string town,PopulationOccupation initial,PopulationOccupation trade,bool story=false)
            =>new(id,story?"CH-test":"",id,"Original history of "+id,town,"Home",false,story,initial,trade,"ForgeStall",3);
        var smith=Person("smith","Hearthspire",PopulationOccupation.Smith,PopulationOccupation.Smith);
        var resident=Person("resident","Hearthspire",PopulationOccupation.None,PopulationOccupation.Smith);
        var merchant=Person("merchant","Hearthspire",PopulationOccupation.Merchant,PopulationOccupation.Merchant);
        var story=Person("story","Hearthspire",PopulationOccupation.None,PopulationOccupation.None,true);
        var outsider=Person("outsider","Forge town",PopulationOccupation.None,PopulationOccupation.Smith);
        var unqualified=Person("unqualified","Hearthspire",PopulationOccupation.None,PopulationOccupation.None);
        var people=new[]{smith,resident,merchant,story,outsider,unqualified};
        var roster=new PopulationRoster(people);
        var world=new WorldMind();
        foreach(var person in people)world.Register(person.StableId,new PersonalityProfile(.5f,.5f,.5f,.5f,.5f,.5f,.5f,.5f),[]);
        var prior=Guid.NewGuid();
        world.Memory.Add(new(prior,"family",resident.StableId,"Hearthspire",DateTimeOffset.UnixEpoch,"Resident's prior personal history"));
        var occupationEvents=new List<PopulationRoster.CareerEvent>();
        roster.CareerChanged+=e=>occupationEvents.Add(e);
        var job=roster.JobOf(smith.StableId);
        Check(roster.FillVacancies()==0,"streaming/absence does not trigger replacement");
        Check(!roster.TryAssign(resident.StableId,job.Id),"no double assignment into an occupied slot");
        Check(roster.MarkDead(smith.StableId)&&!roster.MarkDead(smith.StableId),"death is idempotent");
        Check(job.Occupant==null&&roster.JobOf(smith.StableId)==null,"death vacates job");
        Check(!roster.TryAssign(outsider.StableId,job.Id)&&!roster.TryAssign(unqualified.StableId,job.Id)&&!roster.TryAssign(smith.StableId,job.Id),"foreign, unqualified and dead ineligible");
        Check(roster.GrantQualification(story.StableId,PopulationOccupation.Smith),"training eligibility is independently recorded");
        Check(roster.FillVacancies()==1&&roster.JobOf(resident.StableId)==job,"existing resident fills same job, not named character");
        Check(job.Landmark=="ForgeStall"&&job.StationIndex==3&&job.Occupation==PopulationOccupation.Smith,"same workplace and profession survive worker death");
        Check(resident.Biography=="Original history of resident"&&resident.InitialOccupation==PopulationOccupation.None&&world.Memory.Knows(resident.StableId,prior),"original biography and personal memories survive new job");
        Check(occupationEvents.Any(e=>e.Character==resident.StableId&&e.Reason=="appointed"),"appointment event belongs to successor");
        Check(world.Memory.Knows(resident.StableId,prior)&&!world.Memory.Knows(smith.StableId,prior),"no memory identity reassignment");
        Check(roster.GrantQualification(merchant.StableId,PopulationOccupation.Smith),"explicit new qualification");
        Check(roster.Release(resident.StableId)&&roster.TryAssign(merchant.StableId,job.Id),"qualified worker transfers");
        Check(roster.Jobs.Single(j=>j.Occupation==PopulationOccupation.Merchant).Occupant==null,"prior role now vacant");
        var json=new JsonSerializerOptions{IncludeFields=true};
        var snapshot=JsonSerializer.Deserialize<PopulationRoster.Snapshot>(JsonSerializer.Serialize(roster.Capture(),json),json)!;
        var restored=new PopulationRoster(people);
        restored.Restore(snapshot);
        Check(restored.IsDead(smith.StableId)&&restored.OccupationOf(merchant.StableId)==PopulationOccupation.Smith,"save round trip keeps death and assignment");
        Check(restored.IsQualified(merchant.StableId,PopulationOccupation.Smith)&&restored.History.Count()==roster.History.Count(),"save round trip keeps qualifications and career history");
        Check(restored.FillVacancies()==0,"no eligible merchant; job stays vacant");
        var bad=restored.Capture();bad.Jobs.Single(x=>x.Job==job.Id).Occupant=smith.StableId;
        bool rejected=false;try{restored.Restore(bad);}catch(ArgumentException){rejected=true;}
        Check(rejected&&restored.OccupationOf(merchant.StableId)==PopulationOccupation.Smith,"invalid saved dead assignment rejected before mutation");
        Console.WriteLine("Population roster specifications passed.");
    }
}
