using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>Institutions own offices and standing orders. Characters hold posts, never become institutions.</summary>
public enum GovernmentSelection { ClanCouncil, ElectedSteward, PortCouncil, DynasticAppointment, ElectedAssembly }
public enum MilitaryStandingOrder { RoutinePatrol, HoldCheckpoints, ReinforcedPatrol, InvestigateReports, ProtectAssembly, StandDown }
public enum CivicIncidentKind { Assault, CivilianDeath, ServiceDeath, Theft, Aid, CorruptionEvidence, Petition, SupplyDisruption, Protest }
public enum CivicPlatform { Security, Reform, Relief }

public sealed class GovernmentCharter
{
    public string Id { get; }
    public string Seat { get; }
    public string Landmark { get; }
    public string OfficeJob { get; }
    public string Institution { get; }
    public GovernmentSelection Selection { get; }
    public PopulationOccupation OfficeRole { get; }
    public int TermHours { get; }
    public GovernmentCharter(string id,string seat,string landmark,string job,string institution,GovernmentSelection selection,PopulationOccupation role,int termHours=168)
    {Id=id;Seat=seat;Landmark=landmark;OfficeJob=job;Institution=institution;Selection=selection;OfficeRole=role;TermHours=termHours;}
    public bool Elected=>Selection==GovernmentSelection.ElectedSteward||Selection==GovernmentSelection.ElectedAssembly;
    public bool Strict=>Selection==GovernmentSelection.ClanCouncil||Selection==GovernmentSelection.DynasticAppointment;

    // Each institution follows the existing world bible; administrative seats are not new sovereigns.
    public static GovernmentCharter[] Canon()=>new[]{
        new GovernmentCharter("C01","C01 Ember hearth-clans/Hearthspire (Ember city)","City archive","job:government:C01:administrator","Clan councils / forge guilds",GovernmentSelection.ClanCouncil,PopulationOccupation.CivicOfficial),
        new GovernmentCharter("C02","C02 River covenant/Confluence council town","Water council hall","job:CH017","Water councils",GovernmentSelection.ElectedSteward,PopulationOccupation.Steward),
        new GovernmentCharter("C03","C03 Strait confederacy/Western harbour","Port council house","job:government:C03:administrator","Port councils",GovernmentSelection.PortCouncil,PopulationOccupation.CivicOfficial),
        new GovernmentCharter("C04","C04 Highland dominion/Celestial capital","Coronation ground","job:CH044","Celestial Dynasty",GovernmentSelection.DynasticAppointment,PopulationOccupation.Steward),
        new GovernmentCharter("C05","C05 Free hearth communities/Free Hearth crossroads","Assembly hall","job:CH025","Elected assemblies",GovernmentSelection.ElectedAssembly,PopulationOccupation.Steward)
    };
    public static string Polity(string settlement)=>string.IsNullOrEmpty(settlement)?"":settlement.Split(' ')[0];
}

public sealed class GovernmentSimulation
{
    [Serializable] public sealed class District
    {
        public string Settlement, Reason, Issuer;
        public int Security, Legitimacy, Hardship, Revision;
        public MilitaryStandingOrder Order;
        public long OverrideUntil;
    }
    [Serializable] public sealed class Report
    {
        public string Id, Settlement, Actor, Subject, Witness;
        public CivicIncidentKind Kind;
        public long Due;
    }
    [Serializable] public sealed class Case
    {
        public string Settlement, Suspect;
        public int Evidence;
    }
    [Serializable] public sealed class Nomination {public string Polity, Candidate;public CivicPlatform Platform;}
    [Serializable] public sealed class OfficeState {public string Polity;public long NextSelection;public bool WasOccupied;public CivicPlatform Mandate;}
    [Serializable] public sealed class BallotResult {public string Candidate;public int Votes;public CivicPlatform Platform;}
    [Serializable] public sealed class SelectionRecord
    {public string Polity, Previous, Winner;public long Hour;public bool Election;public BallotResult[] Ballots;}
    [Serializable] public sealed class Decision
    {public string Settlement, Reason, Issuer;public long Hour;public MilitaryStandingOrder Order;}
    [Serializable] public sealed class Snapshot
    {
        public long Hour;
        public District[] Districts;
        public Report[] Pending;
        public string[] Receipts;
        public Case[] Cases;
        public Nomination[] Candidates;
        public OfficeState[] Offices;
        public SelectionRecord[] Selections;
        public Decision[] Decisions;
    }

    readonly PopulationRoster roster;
    readonly Dictionary<string,GovernmentCharter> charters;
    readonly Dictionary<string,District> districts=new Dictionary<string,District>(StringComparer.Ordinal);
    readonly Dictionary<string,OfficeState> offices=new Dictionary<string,OfficeState>(StringComparer.Ordinal);
    readonly List<Report> pending=new List<Report>();
    readonly HashSet<string> receipts=new HashSet<string>(StringComparer.Ordinal);
    readonly List<Case> cases=new List<Case>();
    readonly List<Nomination> candidates=new List<Nomination>();
    readonly List<SelectionRecord> selections=new List<SelectionRecord>();
    readonly List<Decision> decisions=new List<Decision>();
    readonly Func<string,string,int> rememberedAffinity;
    public long Hour { get; private set; }
    public int Revision { get; private set; }
    public GovernmentSimulation(PopulationRoster people,IEnumerable<GovernmentCharter> definitions=null,Func<string,string,int> affinity=null,IEnumerable<string> settlements=null)
    {
        roster=people??throw new ArgumentNullException(nameof(people));
        rememberedAffinity=affinity??((a,b)=>0);
        charters=(definitions??GovernmentCharter.Canon()).ToDictionary(x=>x.Id,StringComparer.Ordinal);
        foreach(var c in charters.Values)
        {
            if(c.TermHours<=0)throw new ArgumentException("Invalid term");
            roster.DefineOffice(c.OfficeJob,c.Seat,c.Landmark,-1,c.OfficeRole);
            offices.Add(c.Id,new OfficeState{Polity=c.Id,NextSelection=c.Elected?c.TermHours:1,WasOccupied=Holder(c.Id)!=null,Mandate=c.Strict?CivicPlatform.Security:CivicPlatform.Reform});
        }
        // Existing authored public-service posts remain their own work slots, not executive titles.
        foreach(string id in new[]{"job:CH002","job:CH006","job:CH029"})
        {
            var job=roster.FindJob(id);
            if(job!=null&&charters.ContainsKey(GovernmentCharter.Polity(job.Settlement)))
                roster.DefineOffice(job.Id,job.Settlement,job.Landmark,job.StationIndex,job.Occupation);
        }
        foreach(var place in roster.Sheets.Select(s=>s.Settlement).Concat(settlements??Array.Empty<string>()).Concat(charters.Values.Select(c=>c.Seat)).Distinct())
        {
            if(!charters.TryGetValue(GovernmentCharter.Polity(place),out var c))continue;
            bool controlled=PopulationMilitaryPolicy.IsService(PopulationMilitaryPolicy.ServiceRole(place));
            districts.Add(place,new District{Settlement=place,Security=controlled?35:15,Legitimacy=c.Strict?50:65,Hardship=20,
                Order=controlled?MilitaryStandingOrder.HoldCheckpoints:MilitaryStandingOrder.RoutinePatrol,Reason="Initial charter",Issuer=c.Institution});
        }
    }
    static int Meter(int n)=>Math.Max(0,Math.Min(100,n));
    static int Hash(string s){unchecked{int h=17;foreach(char ch in s??"")h=h*31+ch;return h&int.MaxValue;}}
    public IEnumerable<GovernmentCharter> Charters=>charters.Values.OrderBy(c=>c.Id,StringComparer.Ordinal);
    public string Holder(string polity)=>charters.TryGetValue(polity,out var c)?roster.FindJob(c.OfficeJob)?.Occupant:null;
    public District DistrictOf(string settlement)=>settlement!=null&&districts.TryGetValue(settlement,out var d)?Copy(d):null;
    public MilitaryStandingOrder OrderFor(string settlement)=>DistrictOf(settlement)?.Order??MilitaryStandingOrder.RoutinePatrol;
    public int OrderRevision(string settlement)=>DistrictOf(settlement)?.Revision??0;
    public bool IsPersonOfInterest(string settlement,string suspect)=>cases.Any(c=>c.Settlement==settlement&&c.Suspect==suspect&&c.Evidence>=3);
    public IEnumerable<SelectionRecord> Elections=>selections.Select(Copy);
    public IEnumerable<Decision> Decisions=>decisions.Select(Copy);
    public IEnumerable<Case> Cases=>cases.Select(Copy);

    bool Voter(PopulationCharacterSheet s)=>s!=null&&!roster.IsDead(s.StableId)&&!roster.IsServing(s.StableId)&&
        roster.OccupationOf(s.StableId)!=PopulationOccupation.Bandit&&s.InitialOccupation!=PopulationOccupation.Bandit;
    bool Eligible(GovernmentCharter c,string id)
    {
        var s=roster.SheetOf(id);var job=roster.JobOf(id);
        return Voter(s)&&s.Settlement==c.Seat&&(job==null||!job.Controlled||job.Id==c.OfficeJob);
    }
    // Candidacy is an explicit commitment, not an inherited identity.
    public bool Nominate(string polity,string candidate,CivicPlatform platform)
    {
        if(!charters.TryGetValue(polity,out var c)||c.Selection==GovernmentSelection.DynasticAppointment||!Eligible(c,candidate)||
            !Enum.IsDefined(typeof(CivicPlatform),platform)||candidates.Any(n=>n.Polity==polity&&n.Candidate==candidate))return false;
        candidates.Add(new Nomination{Polity=polity,Candidate=candidate,Platform=platform});return true;
    }
    // Actor attribution is permitted only for an actual local witness. Anonymous confirmed casualties
    // increase regional pressure but cannot put an innocent/unseen actor on a watch list.
    public bool SubmitReport(string id,string settlement,CivicIncidentKind kind,string actor,string subject,string witness)
    {
        if(string.IsNullOrWhiteSpace(id)||settlement==null||!districts.ContainsKey(settlement)||!Enum.IsDefined(typeof(CivicIncidentKind),kind))return false;
        bool attributable=!string.IsNullOrWhiteSpace(actor);
        if(attributable)
        {
            var source=roster.SheetOf(witness);
            if(source==null||source.Settlement!=settlement||roster.IsDead(witness))return false;
        }
        else if(kind!=CivicIncidentKind.CivilianDeath&&kind!=CivicIncidentKind.ServiceDeath&&kind!=CivicIncidentKind.SupplyDisruption)return false;
        if(!receipts.Add(id))return false;
        pending.Add(new Report{Id=id,Settlement=settlement,Kind=kind,Actor=actor??"",Subject=subject??"",Witness=witness??"",Due=Hour+(attributable?1:6)});
        return true;
    }
    // Current lawful holder can issue a finite order in their own jurisdiction.
    public bool IssueOrder(string polity,string holder,string settlement,MilitaryStandingOrder order,int durationHours,string reason)
    {
        if(string.IsNullOrEmpty(holder)||Holder(polity)!=holder||roster.IsDead(holder)||!districts.TryGetValue(settlement,out var d)||
            GovernmentCharter.Polity(settlement)!=polity||durationHours<1||durationHours>24||string.IsNullOrWhiteSpace(reason)||
            !Enum.IsDefined(typeof(MilitaryStandingOrder),order))return false;
        d.OverrideUntil=Hour+durationHours;SetOrder(d,order,reason,holder);return true;
    }
    // Quest/constitutional adapter: only call after an authenticated dynastic succession decision,
    // never from a periodic election or merely because an NPC is idle. Qualification is separate.
    public bool ConfirmDynasticAppointment(string decisionReceipt,string polity,string candidate)
    {
        if(string.IsNullOrWhiteSpace(decisionReceipt)||!charters.TryGetValue(polity,out var c)||c.Selection!=GovernmentSelection.DynasticAppointment||
           Holder(polity)!=null||!Eligible(c,candidate)||!roster.IsQualified(candidate,c.OfficeRole)||receipts.Contains("succession:"+decisionReceipt))return false;
        if(!roster.TryAppointOffice(candidate,c.OfficeJob))return false;
        receipts.Add("succession:"+decisionReceipt);
        selections.Add(new SelectionRecord{Polity=polity,Previous="",Winner=candidate,Hour=Hour,Election=false,Ballots=Array.Empty<BallotResult>()});
        return true;
    }
    public bool AppointStaff(string polity,string holder,string candidate,string jobId)
    {
        if(string.IsNullOrEmpty(holder)||Holder(polity)!=holder||roster.IsDead(holder)||charters.Values.Any(c=>c.OfficeJob==jobId))return false;
        var job=roster.FindJob(jobId);var sheet=roster.SheetOf(candidate);
        if(job==null||!job.Controlled||job.Occupant!=null||GovernmentCharter.Polity(job.Settlement)!=polity||
           !Voter(sheet)||sheet.Settlement!=job.Settlement||roster.JobOf(candidate)?.Controlled==true||!roster.IsQualified(candidate,job.Occupation))return false;
        return roster.TryAppointOffice(candidate,jobId);
    }
    public bool ClearCase(string polity,string holder,string settlement,string suspect)
    {
        if(string.IsNullOrEmpty(holder)||Holder(polity)!=holder||roster.IsDead(holder)||GovernmentCharter.Polity(settlement)!=polity)return false;
        return cases.RemoveAll(c=>c.Settlement==settlement&&c.Suspect==suspect)>0;
    }

    // Called with world-clock hours whether or not the settlement is currently rendered.
    // Bounded catch-up, no double processing on repeated ticks or backwards clock.
    public void AdvanceTo(long hour)
    {
        if(hour<=Hour)return;
        long end=Math.Min(hour,Hour+168);
        while(Hour<end)
        {
            Hour++;
            foreach(var report in pending.Where(r=>r.Due<=Hour).OrderBy(r=>r.Id,StringComparer.Ordinal).ToArray())
            {Apply(report);pending.Remove(report);}
            foreach(var d in districts.Values.OrderBy(d=>d.Settlement,StringComparer.Ordinal))
            {
                if(Hour%6==0)d.Security=Meter(d.Security-1);
                if(Hour%24==0&&d.Order==MilitaryStandingOrder.HoldCheckpoints)d.Legitimacy=Meter(d.Legitimacy-1);
                if(d.OverrideUntil<=Hour)Decide(d);
            }
            foreach(var c in Charters)
            {
                var state=offices[c.Id];
                if(c.Selection==GovernmentSelection.DynasticAppointment)continue; // no invented hereditary heirs
                bool occupied=Holder(c.Id)!=null;
                if(c.Elected&&state.WasOccupied&&!occupied)state.NextSelection=Math.Min(state.NextSelection,Hour+24);
                if(Hour>=state.NextSelection&&(c.Elected||!occupied))
                {
                    Select(c);
                    state.NextSelection=Hour+(c.Elected&&Holder(c.Id)!=null?c.TermHours:24);
                }
                state.WasOccupied=Holder(c.Id)!=null;
            }
        }
    }
    void Apply(Report r)
    {
        var d=districts[r.Settlement];
        int security=0, legitimacy=0, hardship=0, evidence=0;
        switch(r.Kind)
        {
            case CivicIncidentKind.Assault:security=8;legitimacy=-2;evidence=1;break;
            case CivicIncidentKind.CivilianDeath:security=25;legitimacy=-8;evidence=3;break;
            case CivicIncidentKind.ServiceDeath:security=30;legitimacy=-5;evidence=3;break;
            case CivicIncidentKind.Theft:security=5;hardship=3;evidence=1;break;
            case CivicIncidentKind.Aid:security=-5;legitimacy=6;hardship=-10;break;
            case CivicIncidentKind.CorruptionEvidence:legitimacy=-14;security=5;break;
            case CivicIncidentKind.Petition:legitimacy=-2;break;
            case CivicIncidentKind.SupplyDisruption:hardship=20;legitimacy=-5;security=5;break;
            case CivicIncidentKind.Protest:legitimacy=-6;security=7;break;
        }
        d.Security=Meter(d.Security+security);d.Legitimacy=Meter(d.Legitimacy+legitimacy);d.Hardship=Meter(d.Hardship+hardship);
        if(evidence>0&&!string.IsNullOrEmpty(r.Actor))
        {
            var c=cases.Find(x=>x.Settlement==r.Settlement&&x.Suspect==r.Actor);
            if(c==null){c=new Case{Settlement=r.Settlement,Suspect=r.Actor};cases.Add(c);}
            c.Evidence=Meter(c.Evidence+evidence);
        }
        if(d.OverrideUntil<=Hour)Decide(d);
    }
    void Decide(District d)
    {
        var c=charters[GovernmentCharter.Polity(d.Settlement)];
        var mandate=offices[c.Id].Mandate;
        int reinforcementThreshold=mandate==CivicPlatform.Security?40:50;
        var order=MilitaryStandingOrder.RoutinePatrol;string why="Routine public order";
        if(d.Security>=70){order=c.Strict?MilitaryStandingOrder.HoldCheckpoints:MilitaryStandingOrder.ReinforcedPatrol;why="High security pressure";}
        else if(d.Security>=reinforcementThreshold){order=MilitaryStandingOrder.ReinforcedPatrol;why="Reported disorder";}
        else if(cases.Any(x=>x.Settlement==d.Settlement&&x.Evidence>=3)&&d.Security>=25)
        {order=MilitaryStandingOrder.InvestigateReports;why="Reported person of interest";}
        else if(!c.Strict&&d.Legitimacy<(mandate==CivicPlatform.Reform?55:45)){order=MilitaryStandingOrder.ProtectAssembly;why="Public confidence requires a hearing";}
        else if(c.Strict&&PopulationMilitaryPolicy.IsService(PopulationMilitaryPolicy.ServiceRole(d.Settlement)))
        {order=MilitaryStandingOrder.HoldCheckpoints;why="Standing controlled-settlement policy";}
        else if(!c.Strict&&d.Hardship>=(mandate==CivicPlatform.Relief?45:60)){order=MilitaryStandingOrder.StandDown;why="Relief takes priority";}
        SetOrder(d,order,why,c.Institution);
    }
    void SetOrder(District d,MilitaryStandingOrder order,string reason,string issuer)
    {
        if(d.Order==order&&d.Issuer==issuer&&d.Reason==reason)return;
        d.Order=order;d.Reason=reason;d.Issuer=issuer;d.Revision++;Revision++;
        decisions.Add(new Decision{Settlement=d.Settlement,Order=order,Reason=reason,Issuer=issuer,Hour=Hour});
    }
    void Select(GovernmentCharter c)
    {
        string incumbent=Holder(c.Id);
        var nominees=candidates.Where(n=>n.Polity==c.Id&&Eligible(c,n.Candidate)).Select(Copy).ToList();
        if(incumbent!=null&&Eligible(c,incumbent)&&!nominees.Any(n=>n.Candidate==incumbent))
            nominees.Add(new Nomination{Polity=c.Id,Candidate=incumbent,Platform=CivicPlatform.Security});
        // Existing unoccupied background adults may stand; named story NPCs need deliberate nomination.
        foreach(var s in roster.Sheets.Where(s=>!s.StoryProtected&&roster.JobOf(s.StableId)==null&&Eligible(c,s.StableId))
            .OrderBy(s=>Hash(s.StableId+Hour/Math.Max(1,c.TermHours))).ThenBy(s=>s.StableId,StringComparer.Ordinal).Take(2))
            if(!nominees.Any(n=>n.Candidate==s.StableId))nominees.Add(new Nomination{Polity=c.Id,Candidate=s.StableId,Platform=(CivicPlatform)(Hash(s.StableId)%3)});
        if(nominees.Count==0)return;
        var results=nominees.Select(n=>new BallotResult{Candidate=n.Candidate,Platform=n.Platform}).ToArray();
        var electorate=roster.Sheets.Where(s=>Voter(s)&&GovernmentCharter.Polity(s.Settlement)==c.Id);
        // Non-elected councils choose an administrator from qualified/eligible residents, not a sovereign election.
        if(!c.Elected)electorate=electorate.Where(s=>s.Settlement==c.Seat);
        foreach(var voter in electorate)
        {
            var d=districts[voter.Settlement];
            int Score(BallotResult b)
            {
                int issue=b.Platform==CivicPlatform.Security?d.Security:b.Platform==CivicPlatform.Reform?100-d.Legitimacy:d.Hardship;
                int performance=b.Candidate==incumbent?(d.Legitimacy-50)/2:0;
                return issue+performance+Hash(voter.StableId+"|"+b.Candidate)%21+Math.Max(-40,Math.Min(40,rememberedAffinity(voter.StableId,b.Candidate)));
            }
            var ballot=results.OrderByDescending(Score).ThenBy(b=>b.Candidate,StringComparer.Ordinal).First();
            ballot.Votes++;
        }
        if(results.Sum(b=>b.Votes)==0)return;
        var winner=results.OrderByDescending(b=>b.Votes).ThenByDescending(b=>b.Candidate==incumbent).ThenBy(b=>b.Candidate,StringComparer.Ordinal).First().Candidate;
        if(winner!=incumbent)
        {
            // Winning the charter mandate is a civic qualification, not learned combat or trade expertise.
            if(!roster.IsQualified(winner,c.OfficeRole))roster.GrantQualification(winner,c.OfficeRole);
            if(incumbent!=null)roster.Release(incumbent);
            if(!roster.TryAppointOffice(winner,c.OfficeJob))throw new InvalidOperationException("Eligible office appointment failed");
        }
        offices[c.Id].Mandate=results.Single(b=>b.Candidate==winner).Platform;
        if(c.Elected)
        {
            int confidence=results.Single(b=>b.Candidate==winner).Votes*100/results.Sum(b=>b.Votes);
            foreach(var d in districts.Values.Where(d=>GovernmentCharter.Polity(d.Settlement)==c.Id))
                d.Legitimacy=Meter(d.Legitimacy+(confidence>=60?4:1));
        }
        selections.Add(new SelectionRecord{Polity=c.Id,Previous=incumbent??"",Winner=winner,Hour=Hour,Election=c.Elected,Ballots=results});
        candidates.RemoveAll(n=>n.Polity==c.Id);
    }

    static District Copy(District d)=>new District{Settlement=d.Settlement,Reason=d.Reason,Issuer=d.Issuer,Security=d.Security,Legitimacy=d.Legitimacy,Hardship=d.Hardship,Revision=d.Revision,Order=d.Order,OverrideUntil=d.OverrideUntil};
    static Report Copy(Report r)=>new Report{Id=r.Id,Settlement=r.Settlement,Actor=r.Actor,Subject=r.Subject,Witness=r.Witness,Kind=r.Kind,Due=r.Due};
    static Case Copy(Case c)=>new Case{Settlement=c.Settlement,Suspect=c.Suspect,Evidence=c.Evidence};
    static Nomination Copy(Nomination n)=>new Nomination{Polity=n.Polity,Candidate=n.Candidate,Platform=n.Platform};
    static OfficeState Copy(OfficeState o)=>new OfficeState{Polity=o.Polity,NextSelection=o.NextSelection,WasOccupied=o.WasOccupied,Mandate=o.Mandate};
    static Decision Copy(Decision d)=>new Decision{Settlement=d.Settlement,Reason=d.Reason,Issuer=d.Issuer,Hour=d.Hour,Order=d.Order};
    static SelectionRecord Copy(SelectionRecord s)=>new SelectionRecord{Polity=s.Polity,Previous=s.Previous,Winner=s.Winner,Hour=s.Hour,Election=s.Election,
        Ballots=s.Ballots.Select(b=>new BallotResult{Candidate=b.Candidate,Votes=b.Votes,Platform=b.Platform}).ToArray()};
    public Snapshot Capture()=>new Snapshot{Hour=Hour,Districts=districts.Values.Select(Copy).ToArray(),Pending=pending.Select(Copy).ToArray(),
        Receipts=receipts.OrderBy(x=>x,StringComparer.Ordinal).ToArray(),Cases=cases.Select(Copy).ToArray(),Candidates=candidates.Select(Copy).ToArray(),
        Offices=offices.Values.Select(Copy).ToArray(),Selections=selections.Select(Copy).ToArray(),Decisions=decisions.Select(Copy).ToArray()};
    static bool ValidOrder(MilitaryStandingOrder o)=>Enum.IsDefined(typeof(MilitaryStandingOrder),o);
    static bool ValidPlatform(CivicPlatform p)=>Enum.IsDefined(typeof(CivicPlatform),p);
    public void Validate(Snapshot s)
    {
        if(s==null||s.Hour<0||s.Districts==null||s.Pending==null||s.Receipts==null||s.Cases==null||s.Candidates==null||s.Offices==null||s.Selections==null||s.Decisions==null||
           s.Districts.Length!=districts.Count||s.Offices.Length!=offices.Count)throw new ArgumentException("Invalid government state");
        var ids=new HashSet<string>(StringComparer.Ordinal);
        foreach(var d in s.Districts)if(d==null||d.Settlement==null||!districts.ContainsKey(d.Settlement)||!ids.Add(d.Settlement)||d.Security!=Meter(d.Security)||d.Legitimacy!=Meter(d.Legitimacy)||d.Hardship!=Meter(d.Hardship)||d.Revision<0||d.OverrideUntil<0||!ValidOrder(d.Order)||d.Reason==null||d.Issuer==null)throw new ArgumentException("Invalid district");
        ids.Clear();foreach(var o in s.Offices)if(o==null||o.Polity==null||!offices.ContainsKey(o.Polity)||!ids.Add(o.Polity)||o.NextSelection<0||!ValidPlatform(o.Mandate))throw new ArgumentException("Invalid office");
        ids.Clear();foreach(var id in s.Receipts)if(string.IsNullOrWhiteSpace(id)||!ids.Add(id))throw new ArgumentException("Invalid receipt");
        var seen=new HashSet<string>(StringComparer.Ordinal);
        foreach(var r in s.Pending)if(r==null||r.Id==null||!ids.Contains(r.Id)||!seen.Add(r.Id)||r.Settlement==null||!districts.ContainsKey(r.Settlement)||r.Due<=s.Hour||!Enum.IsDefined(typeof(CivicIncidentKind),r.Kind)||r.Actor==null||r.Subject==null||r.Witness==null||(!string.IsNullOrEmpty(r.Actor)&&roster.SheetOf(r.Witness)?.Settlement!=r.Settlement))throw new ArgumentException("Invalid pending report");
        seen.Clear();foreach(var c in s.Cases)if(c==null||c.Settlement==null||!districts.ContainsKey(c.Settlement)||string.IsNullOrEmpty(c.Suspect)||c.Evidence<=0||c.Evidence>100||!seen.Add(c.Settlement+"\n"+c.Suspect))throw new ArgumentException("Invalid case");
        seen.Clear();foreach(var n in s.Candidates)if(n==null||n.Polity==null||!charters.TryGetValue(n.Polity,out var c)||roster.SheetOf(n.Candidate)?.Settlement!=c.Seat||!ValidPlatform(n.Platform)||!seen.Add(n.Polity+"\n"+n.Candidate))throw new ArgumentException("Invalid nomination");
        foreach(var x in s.Selections)if(x==null||x.Polity==null||!charters.ContainsKey(x.Polity)||roster.SheetOf(x.Winner)==null||x.Hour<0||x.Hour>s.Hour||x.Ballots==null||x.Ballots.Any(b=>b==null||roster.SheetOf(b.Candidate)==null||b.Votes<0||!ValidPlatform(b.Platform)))throw new ArgumentException("Invalid selection");
        foreach(var d in s.Decisions)if(d==null||d.Settlement==null||!districts.ContainsKey(d.Settlement)||d.Hour<0||d.Hour>s.Hour||!ValidOrder(d.Order)||d.Reason==null||d.Issuer==null)throw new ArgumentException("Invalid order history");
    }
    public void Restore(Snapshot s)
    {
        Validate(s);Hour=s.Hour;Revision++;
        foreach(var d in s.Districts)districts[d.Settlement]=Copy(d);
        foreach(var o in s.Offices)offices[o.Polity]=Copy(o);
        pending.Clear();pending.AddRange(s.Pending.Select(Copy));receipts.Clear();foreach(var id in s.Receipts)receipts.Add(id);
        cases.Clear();cases.AddRange(s.Cases.Select(Copy));candidates.Clear();candidates.AddRange(s.Candidates.Select(Copy));
        selections.Clear();selections.AddRange(s.Selections.Select(Copy));decisions.Clear();decisions.AddRange(s.Decisions.Select(Copy));
    }
}
