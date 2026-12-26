using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>One world roster, including streamed-out residents. Jobs can outlive occupants.</summary>
public sealed class PopulationRoster
{
    public sealed class Vacancy
    {
        public string Id { get; }
        public string Settlement { get; }
        public string Landmark { get; internal set; }
        public int StationIndex { get; internal set; }
        public PopulationOccupation Occupation { get; }
        public bool Automatic { get; internal set; }
        public bool Controlled { get; internal set; }
        internal bool Supplemental { get; }
        public string Occupant { get; internal set; }
        internal Vacancy(string id,string settlement,string landmark,int stationIndex,PopulationOccupation occupation)
        {Id=id;Settlement=settlement;Landmark=landmark;StationIndex=stationIndex;Occupation=occupation;Controlled=true;Supplemental=true;}
        internal Vacancy(PopulationCharacterSheet sheet)
        {
            Id="job:"+sheet.StableId; Settlement=sheet.Settlement; Landmark=sheet.InitialWorkLandmark;StationIndex=sheet.InitialWorkStationIndex;
            Occupation=sheet.InitialOccupation; Automatic=!sheet.StoryProtected&&!PopulationMilitaryPolicy.IsService(Occupation); Occupant=sheet.StableId;
        }
    }
    [Serializable] public sealed class Residence { public string Character, Settlement; }
    [Serializable] public sealed class JobState { public string Job, Occupant; }
    [Serializable] public sealed class CareerEvent { public string Character, Job, Occupation, Reason; }
    [Serializable] public sealed class Qualification { public string Character; public PopulationOccupation Occupation; }
    [Serializable] public sealed class Snapshot
    {
        public JobState[] Jobs; public string[] Dead; public CareerEvent[] History; public Qualification[] Qualifications; public Residence[] Residences;
    }

    readonly HashSet<string> residenceSites=new HashSet<string>(StringComparer.Ordinal);
    readonly Dictionary<string,PopulationCharacterSheet> sheets=new Dictionary<string,PopulationCharacterSheet>(StringComparer.Ordinal);
    readonly Dictionary<string,Vacancy> jobs=new Dictionary<string,Vacancy>(StringComparer.Ordinal);
    readonly Dictionary<string,Vacancy> assigned=new Dictionary<string,Vacancy>(StringComparer.Ordinal);
    readonly HashSet<string> dead=new HashSet<string>(StringComparer.Ordinal);
    readonly List<CareerEvent> history=new List<CareerEvent>();
    readonly Dictionary<string,HashSet<PopulationOccupation>> earned=new Dictionary<string,HashSet<PopulationOccupation>>(StringComparer.Ordinal);
    public int Revision { get; private set; }
    public event Action<CareerEvent> CareerChanged;
    public IEnumerable<Vacancy> Jobs=>jobs.Values.OrderBy(j=>j.Id,StringComparer.Ordinal);
    public IEnumerable<CareerEvent> History=>history.Select(Copy);
    public int Count=>sheets.Count;
    public IEnumerable<PopulationCharacterSheet> Sheets=>sheets.Values.OrderBy(s=>s.StableId,StringComparer.Ordinal);
    public PopulationCharacterSheet SheetOf(string id)=>id!=null&&sheets.TryGetValue(id,out var sheet)?sheet:null;
    public Vacancy FindJob(string id)=>id!=null&&jobs.TryGetValue(id,out var job)?job:null;
    // Only the government bootstrap defines institutional posts. Existing offices reuse their original workplace.
    internal void DefineOffice(string id,string settlement,string landmark,int stationIndex,PopulationOccupation role)
    {
        if(jobs.TryGetValue(id,out var existing))
        {
            if(existing.Settlement!=settlement||existing.Occupation!=role)throw new InvalidOperationException("Office does not match roster: "+id);
            existing.Controlled=true;existing.Automatic=false;existing.Landmark=landmark;existing.StationIndex=stationIndex;return;
        }
        jobs.Add(id,new Vacancy(id,settlement,landmark,stationIndex,role));Revision++;
    }

    public PopulationRoster(IEnumerable<PopulationCharacterSheet> source)
    {
        foreach(var sheet in source)
        {
            sheets.Add(sheet.StableId,sheet); if(!string.IsNullOrEmpty(sheet.AuthoredSettlement))residenceSites.Add(sheet.AuthoredSettlement);
            if(sheet.InitialOccupation==PopulationOccupation.None) continue;
            var job=new Vacancy(sheet); jobs.Add(job.Id,job); assigned.Add(sheet.StableId,job);
            Record(sheet.StableId,job,"initial");
        }
    }
    public void RegisterResidenceSites(IEnumerable<string> settlements){foreach(var site in settlements)if(!string.IsNullOrEmpty(site))residenceSites.Add(site);}
    public bool CanRelocate(string id,string destination)=>sheets.TryGetValue(id,out var s)&&!IsDead(id)&&!s.StoryProtected&&!IsServing(id)&&OccupationOf(id)!=PopulationOccupation.Bandit&&JobOf(id)?.Controlled!=true&&residenceSites.Contains(destination)&&s.Settlement!=destination;
    public bool Relocate(string id,string destination)
    {
        if(!CanRelocate(id,destination))return false;
        Release(id);sheets[id].Settlement=destination;Revision++;return true;
    }
    public string SettlementInSnapshot(Snapshot snapshot,string id)=>snapshot?.Residences?.FirstOrDefault(x=>x.Character==id)?.Settlement??SheetOf(id)?.AuthoredSettlement;
    static CareerEvent Copy(CareerEvent e)=>new CareerEvent {Character=e.Character,Job=e.Job,Occupation=e.Occupation,Reason=e.Reason};
    void Append(CareerEvent entry){history.Add(entry);CareerChanged?.Invoke(Copy(entry));}
    void Record(string id,Vacancy job,string reason)=>Append(new CareerEvent
        {Character=id,Job=job?.Id??"",Occupation=(job?.Occupation??PopulationOccupation.None).ToString(),Reason=reason});
    public bool IsDead(string id)=>dead.Contains(id);
    public Vacancy JobOf(string id)=>assigned.TryGetValue(id,out var job)?job:null;
    public PopulationOccupation OccupationOf(string id)=>JobOf(id)?.Occupation??PopulationOccupation.None;

    public bool IsServing(string id)=>PopulationMilitaryPolicy.IsService(OccupationOf(id));

    // Status is derived from the durable career history rather than a second mutable identity.
    public PopulationServiceStatus ServiceStatusOf(string id)
    {
        if(IsServing(id))return PopulationServiceStatus.Active;
        var last=history.LastOrDefault(e=>e.Character==id&&Enum.TryParse(e.Occupation,out PopulationOccupation role)&&
            PopulationMilitaryPolicy.IsService(role)&&e.Reason!="qualified");
        if(last==null)return PopulationServiceStatus.NeverServed;
        if(IsDead(id))return PopulationServiceStatus.Deceased;
        switch(last.Reason)
        {
            case "retired": return PopulationServiceStatus.Retired;
            case "deserted": return PopulationServiceStatus.Deserted;
            default: return PopulationServiceStatus.Discharged;
        }
    }
    public bool EndService(string id,PopulationServiceExit exit)
    {
        if(!Enum.IsDefined(typeof(PopulationServiceExit),exit)||!IsServing(id)||IsDead(id))return false;
        return Vacate(id,exit.ToString().ToLowerInvariant());
    }
    public bool Release(string id)=>IsServing(id)?EndService(id,PopulationServiceExit.Discharged):Vacate(id,"left");
    bool Vacate(string id,string reason)
    {
        if(!assigned.TryGetValue(id,out var job)) return false;
        assigned.Remove(id); job.Occupant=null; Record(id,job,reason); Revision++; return true;
    }

    public bool IsQualified(string id,PopulationOccupation occupation)=>sheets.TryGetValue(id,out var sheet)&&
        (sheet.CanTake(occupation)||(earned.TryGetValue(id,out var skills)&&skills.Contains(occupation)));

    // Only call from a real training/quest event; no automatic grant of unrelated expertise.
    public bool GrantQualification(string id,PopulationOccupation occupation)
    {
        if(!sheets.ContainsKey(id)||dead.Contains(id)||occupation==PopulationOccupation.None||occupation==PopulationOccupation.Bandit||
            !Enum.IsDefined(typeof(PopulationOccupation),occupation)||IsQualified(id,occupation))return false;
        if(!earned.TryGetValue(id,out var skills))earned[id]=skills=new HashSet<PopulationOccupation>();
        skills.Add(occupation);Append(new CareerEvent{Character=id,Job="",Occupation=occupation.ToString(),Reason="qualified"});Revision++;return true;
    }

    public bool TryAssign(string id,string jobId)=>Assign(id,jobId,false);
    internal bool TryAppointOffice(string id,string jobId)=>Assign(id,jobId,true);
    bool Assign(string id,string jobId,bool officeMandate)
    {
        if(!sheets.TryGetValue(id,out var sheet)||dead.Contains(id)||!jobs.TryGetValue(jobId,out var job)
            ||job.Controlled!=officeMandate||!string.IsNullOrEmpty(job.Occupant)||sheet.Settlement!=job.Settlement||!IsQualified(id,job.Occupation)) return false;
        Release(id);
        job.Occupant=id; assigned.Add(id,job); Record(id,job,"appointed"); Revision++; return true;
    }

    public bool MarkDead(string id)
    {
        if(!sheets.ContainsKey(id)||!dead.Add(id)) return false;
        var job=JobOf(id);
        if(job!=null){assigned.Remove(id);job.Occupant=null;}
        Record(id,job,"died"); Revision++; return true;
    }

    // Vacant background employment is filled by an existing, living, eligible, jobless local.
    // Never steal a worker from another slot, resurrect anyone, or create an NPC.
    public int FillVacancies()
    {
        int filled=0;
        foreach(var job in Jobs)
        {
            if(!job.Automatic||!string.IsNullOrEmpty(job.Occupant)) continue;
            var eligible=sheets.Values.Where(s=>s.Settlement==job.Settlement && !dead.Contains(s.StableId) &&
                !assigned.ContainsKey(s.StableId) && !s.StoryProtected&&job.Occupation!=PopulationOccupation.Bandit&&IsQualified(s.StableId,job.Occupation))
                .OrderByDescending(s=>s.InitialOccupation==job.Occupation).ThenBy(s=>s.StableId,StringComparer.Ordinal);
            var successor=eligible.FirstOrDefault();
            if(successor!=null&&TryAssign(successor.StableId,job.Id)) filled++;
        }
        return filled;
    }

    public Snapshot Capture()=>new Snapshot {Jobs=Jobs.Select(j=>new JobState{Job=j.Id,Occupant=j.Occupant??""}).ToArray(),
        Dead=dead.OrderBy(x=>x,StringComparer.Ordinal).ToArray(),History=history.Select(Copy).ToArray(),
        Residences=Sheets.Where(s=>s.Settlement!=s.AuthoredSettlement).Select(s=>new Residence{Character=s.StableId,Settlement=s.Settlement}).ToArray(),
        Qualifications=earned.OrderBy(p=>p.Key,StringComparer.Ordinal).SelectMany(p=>p.Value.OrderBy(x=>x).Select(x=>new Qualification{Character=p.Key,Occupation=x})).ToArray()};

    public void Validate(Snapshot snapshot)
    {
        if(snapshot==null||snapshot.Jobs==null||snapshot.Dead==null||snapshot.History==null||
            snapshot.Qualifications==null||snapshot.Jobs.Length>jobs.Count) throw new ArgumentException("Invalid population roster");
        var lost=new HashSet<string>(StringComparer.Ordinal);
        foreach(string id in snapshot.Dead)
            if(id==null||!sheets.ContainsKey(id)||!lost.Add(id))throw new ArgumentException("Invalid death record");
        var qualifications=new HashSet<(string,PopulationOccupation)>();
        foreach(var q in snapshot.Qualifications)
            if(q==null||q.Character==null||!sheets.ContainsKey(q.Character)||q.Occupation==PopulationOccupation.None||q.Occupation==PopulationOccupation.Bandit||
               !Enum.IsDefined(typeof(PopulationOccupation),q.Occupation)||!qualifications.Add((q.Character,q.Occupation)))throw new ArgumentException("Invalid qualification");
        var moved=new HashSet<string>(StringComparer.Ordinal);
        foreach(var r in snapshot.Residences??Array.Empty<Residence>())if(r==null||r.Character==null||!sheets.TryGetValue(r.Character,out var resident)||resident.StoryProtected||r.Settlement==null||!residenceSites.Contains(r.Settlement)||!moved.Add(r.Character))throw new ArgumentException("Invalid resident relocation");
        var seenJobs=new HashSet<string>(StringComparer.Ordinal);
        var seenPeople=new HashSet<string>(StringComparer.Ordinal);
        foreach(var entry in snapshot.Jobs)
        {
            if(entry==null||entry.Job==null||!jobs.TryGetValue(entry.Job,out var job)||!seenJobs.Add(entry.Job))
                throw new ArgumentException("Unknown or duplicate job");
            if(string.IsNullOrEmpty(entry.Occupant))continue;
            if(!sheets.TryGetValue(entry.Occupant,out var person)||lost.Contains(entry.Occupant)
                ||!seenPeople.Add(entry.Occupant)||SettlementInSnapshot(snapshot,person.StableId)!=job.Settlement||!(person.CanTake(job.Occupation)||qualifications.Contains((entry.Occupant,job.Occupation))))
                throw new ArgumentException("Invalid job occupant");
        }
        if(jobs.Values.Any(j=>!j.Supplemental&&!seenJobs.Contains(j.Id)))throw new ArgumentException("Missing original roster job");
        foreach(var e in snapshot.History)
            if(e==null||e.Character==null||!sheets.ContainsKey(e.Character)||e.Job==null||
               (!string.IsNullOrEmpty(e.Job)&&!jobs.ContainsKey(e.Job))||
               !Enum.TryParse(e.Occupation,out PopulationOccupation occupation)||!Enum.IsDefined(typeof(PopulationOccupation),occupation) ||
               !(e.Reason=="initial"||e.Reason=="left"||e.Reason=="appointed"||e.Reason=="died"||e.Reason=="qualified"||(PopulationMilitaryPolicy.IsService(occupation)&&(e.Reason=="discharged"||e.Reason=="retired"||e.Reason=="deserted"))))
                throw new ArgumentException("Invalid career event");
    }

    public void Restore(Snapshot snapshot)
    {
        Validate(snapshot);
        foreach(var sheet in sheets.Values)sheet.Settlement=sheet.AuthoredSettlement;
        foreach(var r in snapshot.Residences??Array.Empty<Residence>())sheets[r.Character].Settlement=r.Settlement;
        dead.Clear(); foreach(var id in snapshot.Dead)dead.Add(id);
        earned.Clear();foreach(var q in snapshot.Qualifications){if(!earned.TryGetValue(q.Character,out var skills))earned[q.Character]=skills=new HashSet<PopulationOccupation>();skills.Add(q.Occupation);}
        assigned.Clear();foreach(var job in jobs.Values)job.Occupant=null;
        foreach(var entry in snapshot.Jobs)
        {
            var job=jobs[entry.Job]; job.Occupant=string.IsNullOrEmpty(entry.Occupant)?null:entry.Occupant;
            if(job.Occupant!=null)assigned.Add(job.Occupant,job);
        }
        history.Clear();history.AddRange(snapshot.History.Select(Copy));Revision++;
    }
}
