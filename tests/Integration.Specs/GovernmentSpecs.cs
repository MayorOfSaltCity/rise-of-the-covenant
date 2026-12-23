using System.Text.Json;

internal static class GovernmentSpecs
{
    public static void Run()
    {
        static void Check(bool ok,string what){if(!ok)throw new Exception("Government: "+what);}
        const string river="C02 River covenant/Confluence council town";
        const string mill="C02 River covenant/Millford village";
        const string capital="C04 Highland dominion/Celestial capital";
        static PopulationCharacterSheet P(string id,string town,PopulationOccupation role,PopulationOccupation trade=PopulationOccupation.None,bool named=false)
            =>new(id,named?id:"",id,"Permanent biography of "+id,town,"Home",false,named,role,trade,"Hall");
        var people=new[]{P("steward",river,PopulationOccupation.Steward,named:true),P("reformer",river,PopulationOccupation.None),
            P("local",river,PopulationOccupation.None),P("smith",river,PopulationOccupation.Smith,PopulationOccupation.Smith),P("farmer",mill,PopulationOccupation.Farmer),
            P("dynast",capital,PopulationOccupation.Steward,named:true),P("heir",capital,PopulationOccupation.None),P("soldier",capital,PopulationOccupation.Soldier),
            P("witness",capital,PopulationOccupation.None)};
        var charters=new[]{new GovernmentCharter("C02",river,"Water council hall","job:steward","Water council",GovernmentSelection.ElectedSteward,PopulationOccupation.Steward,4),
            new GovernmentCharter("C04",capital,"Coronation ground","job:dynast","Dynasty",GovernmentSelection.DynasticAppointment,PopulationOccupation.Steward)};
        var roster=new PopulationRoster(people);
        var g=new GovernmentSimulation(roster,charters,(_,candidate)=>candidate=="reformer"?40:-40);
        Check(g.Holder("C02")=="steward"&&g.Holder("C04")=="dynast","initial offices use existing jobs");
        Check(!g.IssueOrder("C02","local",river,MilitaryStandingOrder.StandDown,2,"illegal")&&
            !g.IssueOrder("C02","steward",capital,MilitaryStandingOrder.StandDown,2,"foreign"),"only current authority in jurisdiction can command");
        Check(g.IssueOrder("C02","steward",river,MilitaryStandingOrder.StandDown,2,"temporary relief"),"lawful order");
        Check(g.OrderFor(river)==MilitaryStandingOrder.StandDown,"immediately visible order");
        Check(!g.SubmitReport("fake",river,CivicIncidentKind.Assault,"CH001","smith","witness"),"no remote witness");
        Check(g.SubmitReport("death1",capital,CivicIncidentKind.ServiceDeath,"CH001","soldier","witness"),"witnessed report");
        Check(!g.SubmitReport("death1",capital,CivicIncidentKind.ServiceDeath,"CH001","soldier","witness"),"idempotent report receipt");
        Check(!g.IsPersonOfInterest(capital,"CH001"),"not omniscient before report arrives");
        g.AdvanceTo(1);
        Check(g.IsPersonOfInterest(capital,"CH001")&&g.OrderFor(capital)==MilitaryStandingOrder.ReinforcedPatrol,"reported death causes operational order and case");
        Check(g.DistrictOf(mill).Security==15&&!g.IsPersonOfInterest(mill,"CH001"),"different locality unchanged");
        Check(g.SubmitReport("unknown",river,CivicIncidentKind.CivilianDeath,"","smith",""),"unattributed loss allowed");
        g.AdvanceTo(2);
        Check(!g.IsPersonOfInterest(river,"CH001")&&g.OrderFor(river)!=MilitaryStandingOrder.StandDown,"anonymous death does not accuse player; finite order expires");
        Check(g.Nominate("C02","reformer",CivicPlatform.Reform),"local candidate");
        Check(!g.Nominate("C04","heir",CivicPlatform.Reform),"dynasty has no invented elections");
        Check(!g.Nominate("C02","soldier",CivicPlatform.Security),"nonresident serving soldier ineligible");
        g.AdvanceTo(4);
        Check(g.Holder("C02")=="reformer"&&roster.OccupationOf("reformer")==PopulationOccupation.Steward,"actual election changes officeholder and job");
        Check(roster.OccupationOf("steward")==PopulationOccupation.None&&people[0].Biography=="Permanent biography of steward","former officeholder retains identity");
        Check(g.Elections.Single().Ballots.Sum(b=>b.Votes)==5,"one ballot per living eligible constituent");
        Check(!g.IssueOrder("C02","steward",river,MilitaryStandingOrder.StandDown,2,"lost office"),"former official loses command authority");
        Check(roster.MarkDead("dynast")&&g.Holder("C04")==null,"death vacates institutional office");
        Check(roster.FillVacancies()==0&&!roster.TryAssign("heir","job:dynast"),"civilian succession cannot fill political post");
        g.AdvanceTo(5);
        Check(g.Holder("C04")==null,"no automatic hereditary successor");
        Check(!g.ConfirmDynasticAppointment("claim","C04","heir"),"unverified qualification cannot take dynastic seat");
        Check(roster.GrantQualification("heir",PopulationOccupation.Steward)&&g.ConfirmDynasticAppointment("claim","C04","heir"),"explicit charter-approved succession");
        Check(g.SubmitReport("aid",mill,CivicIncidentKind.Aid,"CH001","farm","farmer"),"local witnessed aid");
        var json=new JsonSerializerOptions{IncludeFields=true};
        var savedRoster=JsonSerializer.Deserialize<PopulationRoster.Snapshot>(JsonSerializer.Serialize(roster.Capture(),json),json)!;
        var savedGovernment=JsonSerializer.Deserialize<GovernmentSimulation.Snapshot>(JsonSerializer.Serialize(g.Capture(),json),json)!;
        var laterRoster=new PopulationRoster(people);var laterGov=new GovernmentSimulation(laterRoster,charters);
        laterRoster.Restore(savedRoster);laterGov.Restore(savedGovernment);
        Check(laterGov.Holder("C02")=="reformer"&&laterGov.Holder("C04")=="heir"&&laterGov.IsPersonOfInterest(capital,"CH001"),"saved holders and investigations restored");
        Check(!laterGov.SubmitReport("aid",mill,CivicIncidentKind.Aid,"CH001","farm","farmer"),"pending receipt survived load");
        laterGov.AdvanceTo(6);
        Check(laterGov.DistrictOf(mill).Hardship==10,"queued relief resolved once after reload");
        int legitimacy=laterGov.DistrictOf(mill).Legitimacy;laterGov.AdvanceTo(6);
        Check(laterGov.DistrictOf(mill).Legitimacy==legitimacy,"same hour not processed twice");
        var corrupt=laterGov.Capture();corrupt.Districts[0].Security=101;bool rejected=false;
        try{laterGov.Restore(corrupt);}catch(ArgumentException){rejected=true;}
        Check(rejected&&laterGov.DistrictOf(mill).Hardship==10,"invalid snapshot rejected before mutation");

        // An old roster save may omit a newly added institutional vacancy, but not a previously existing job.
        var old=new PopulationRoster(people);var oldState=old.Capture();
        var expanded=new PopulationRoster(people);
        var append=new GovernmentSimulation(expanded,new[]{new GovernmentCharter("C02",river,"Hall","job:government:new","Council",GovernmentSelection.PortCouncil,PopulationOccupation.CivicOfficial)});
        expanded.Restore(oldState);
        Check(expanded.FindJob("job:government:new")!=null&&append.Holder("C02")==null,"optional new office remains vacant on old save");
        Console.WriteLine("Government simulation specifications passed.");
    }
}
