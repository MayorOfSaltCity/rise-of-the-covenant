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
        Check(PopulationMilitaryPolicy.AdditionalPersonnel(32,0)==64&&PopulationMilitaryPolicy.AdditionalPersonnel(13,7)==19&&
            PopulationMilitaryPolicy.AdditionalPersonnel(5,2)==8&&PopulationMilitaryPolicy.AdditionalPersonnel(3,9)==0,"initial two-per-civilian density");
        var watch=Person("watch","Hearthspire",PopulationOccupation.CityWatch,PopulationOccupation.Smith);
        var soldier=Person("soldier","Hearthspire",PopulationOccupation.Soldier,PopulationOccupation.None);
        var localSmith=Person("localSmith","Hearthspire",PopulationOccupation.Smith,PopulationOccupation.Smith);
        var army=new PopulationRoster(new[]{watch,soldier,localSmith});
        string watchPost=army.JobOf("watch").Id;
        Check(army.IsServing("watch")&&army.ServiceStatusOf("soldier")==PopulationServiceStatus.Active,"active assignment determines service");
        Check(army.EndService("watch",PopulationServiceExit.Retired)&&!army.IsServing("watch")&&
            army.ServiceStatusOf("watch")==PopulationServiceStatus.Retired,"retirement releases service");
        Check(army.FillVacancies()==0&&army.JobOf("watch")==null,"no forced re-enlistment");
        Check(army.MarkDead("localSmith")&&army.FillVacancies()==1&&army.OccupationOf("watch")==PopulationOccupation.Smith,
            "retired watch can become a civilian smith");
        Check(watch.Biography=="Original history of watch"&&army.ServiceStatusOf("watch")==PopulationServiceStatus.Retired,"civilian job preserves history");
        Check(army.EndService("soldier",PopulationServiceExit.Deserted)&&army.ServiceStatusOf("soldier")==PopulationServiceStatus.Deserted,
            "desertion is distinct from discharge");
        var recovered=new PopulationRoster(new[]{watch,soldier,localSmith});
        recovered.Restore(JsonSerializer.Deserialize<PopulationRoster.Snapshot>(JsonSerializer.Serialize(army.Capture(),json),json)!);
        Check(recovered.ServiceStatusOf("watch")==PopulationServiceStatus.Retired&&recovered.ServiceStatusOf("soldier")==PopulationServiceStatus.Deserted,
            "former service persists across save/load");
        Check(recovered.TryAssign("watch",watchPost)&&recovered.IsServing("watch"),"explicit reappointment of trained veteran");
        Console.WriteLine("Population roster specifications passed.");
    }
}
