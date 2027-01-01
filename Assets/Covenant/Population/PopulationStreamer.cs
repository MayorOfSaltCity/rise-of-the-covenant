using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Covenant.Characters.Actions;
using Covenant.Combat;
using Covenant.Integration;
using Covenant.Persistence;
using Covenant.WorldMemory;
using UnityEngine;

/// <summary>The roster lives for the whole world, independently of camera-local UMA streaming.</summary>
public sealed class PopulationStreamer : MonoBehaviour, IOptionalSaveParticipant
{
    [SerializeField, Min(10)] float radius = 70;
    [SerializeField, Min(1)] int buildsPerTick = 2;
    [SerializeField] PopulationAnimationLibrary animationLibrary;
    PopulationMember[] members;
    public IReadOnlyList<PopulationMember> Residents=>members??Array.Empty<PopulationMember>();
    [Serializable] sealed class ResidentState
    {
        public string Id;
        public Vector3 Position,Destination;
        public Quaternion Rotation;
        public float Health,Stamina,Hunger,Thirst,Fatigue,Injury;
        public CombatOutcome Outcome;
        public double LastWorld,NextTarget;
        public bool Resting,InteriorDestination;
        public bool InPlayerGroup;
        public PopulationLife.CivilianOrder GroupOrder;
        public Vector3 GroupDestination;
        public CivilianRescueEvidence Rescue;
        public bool AtInterior=>InteriorDestination&&(Position-Destination).sqrMagnitude<.15f*.15f;
    }
    sealed class Residency
    {
        public ResidentState State;
        public PopulationLife Life;
        public CharacterActions Actions;
        public float LastDemand,PreparedAt;
    }
    readonly List<(PopulationMember member,WorldMeshRelevance.Demand demand,bool pinned)> candidates=new List<(PopulationMember,WorldMeshRelevance.Demand,bool)>();
    readonly HashSet<string> wantedVisible=new HashSet<string>(StringComparer.Ordinal);
    readonly HashSet<string> wanted=new HashSet<string>(StringComparer.Ordinal);
    readonly Dictionary<string,Residency> residency=new Dictionary<string,Residency>(StringComparer.Ordinal);
    Covenant.Performance.MobilePerformance performance;
    Covenant.Performance.PerformanceTier previousTier=(Covenant.Performance.PerformanceTier)(-1);
    float nextVegetation;
    Terrain[] renderTerrains=Array.Empty<Terrain>();
    Vector3 previousEye,eyeVelocity;
    float previousViewTime;
    Transform playerTransform;
    bool resumeLogicalClock=true;
    int logicalCursor;
    PopulationNavigation navigation;
    PopulationClock clock;
    NpcWorldHost host;
    WorldSaveService save;
    bool ownsHost;
    int reflectedRevision=-1, successionRevision=-1;
    string initialPayload;
    public PopulationConversations Social {get;private set;}
    public ConversationMind Conversations {get;}=new ConversationMind();
    public FreeWillController FreeWill { get; private set; }
    public PopulationRoster Roster { get; private set; }
    public PopulationHousing Housing { get; private set; }
    public GovernmentSimulation Government { get; private set; }
    public SettlementConstruction Construction { get; private set; }
    public SettlementIndustry Industry { get; private set; }
    [ContextMenu("Industry/Commission complete Hearthspire reproduction")]
    void CommissionHearthspire()
    {
        if(!Application.isPlaying||Industry?.Fabric==null){Debug.LogWarning("Run the world before commissioning Hearthspire.");return;}
        Industry.Fabric.CommissionAll();
        Debug.Log("Hearthspire reproduction commissioned: "+Industry.Fabric.Pending+" capital projects; existing buildings stay visible.");
    }
    [ContextMenu("Industry/Report Hearthspire capital")]
    void ReportHearthspire()
    {
        if(Industry?.Fabric==null)return;
        Debug.Log("Hearthspire capital: "+Industry.Fabric.Count+" registered, "+Industry.Fabric.Healthy+" healthy, "+Industry.Fabric.Pending+" full reconstruction orders.");
        Debug.Log(Industry.Report(Industry.Fabric.Town));
        Debug.Log(Industry.SurvivalReport(Industry.Fabric.Town));
    }

    GovernmentSimulation.Snapshot initialGovernment;
    int reflectedGovernment=-1;
    public string SaveKey=>"world:population-roster";
    public string DefaultPayload=>initialPayload;
    [Serializable] sealed class State { public PopulationRoster.Snapshot Roster; public string Mind; public ConversationMind.Snapshot Conversations; public GovernmentSimulation.Snapshot Government; public FreeWillController.Snapshot Will; public SettlementConstruction.State Construction; public SettlementIndustry.Snapshot Industry; public ResidentState[] Residents; public PopulationHousing.Residence[] Housing; }

    void Awake()
    {
        members=GetComponentsInChildren<PopulationMember>(true);
        navigation=gameObject.AddComponent<PopulationNavigation>();
        clock=gameObject.AddComponent<PopulationClock>();
        if(animationLibrary==null)animationLibrary=PopulationAnimationLibrary.Load();
        if(animationLibrary==null)Debug.LogError("Population animation library missing; routing is still enabled.",this);
        host=FindFirstObjectByType<NpcWorldHost>();
        if(host==null){host=gameObject.AddComponent<NpcWorldHost>();ownsHost=true;}
        host.EnsureWorld();
        var catalog=new PopulationSheetCatalog();
        foreach(var member in members)
        {
            member.gameObject.SetActive(false);
            member.BindSheet(catalog.Resolve(member));
        }
        foreach(var protagonist in members.Where(m=>m.Id=="CH001")) { if(!protagonist.TryGetComponent<IrenPlayer>(out var player))player=protagonist.gameObject.AddComponent<IrenPlayer>(); player.Configure(protagonist,animationLibrary); protagonist.gameObject.SetActive(true);playerTransform=protagonist.transform; }
        foreach(var m in members.Where(m=>m.Id!="CH001")){var marker=m.GetComponent<Covenant.Quests.QuestMarker>();if(marker==null)marker=m.gameObject.AddComponent<Covenant.Quests.QuestMarker>();marker.Configure(m.Id);}
        members=members.Where(m=>m.Id!="CH001").ToArray(); // player protagonist is not a background job candidate
        Roster=new PopulationRoster(members.Select(m=>m.Sheet));
        var world=GameObject.Find("Trivium World");
        var places=world==null?Array.Empty<string>():world.transform.Cast<Transform>().Where(t=>t.name.StartsWith("C0",StringComparison.Ordinal))
            .SelectMany(t=>t.Cast<Transform>().Select(site=>t.name+"/"+site.name)).ToArray();
        Roster.RegisterResidenceSites(places);
        Housing=new PopulationHousing(Roster,world!=null?world.transform:null,members);
        FreeWill=new FreeWillController(Roster);
        Government=new GovernmentSimulation(Roster,affinity:RememberedAffinity,settlements:places);
        initialGovernment=Government.Capture();
        Construction=new SettlementConstruction(Roster,FreeWill,navigation,world!=null?world.transform:null,members);
        Construction.Completed+=RememberConstruction;
        Industry=new SettlementIndustry(Roster,FreeWill,Construction,navigation,world!=null?world.transform:null,members);
        Construction.IndustryBusy=Industry.BusyThisHour;
        Industry.Relocated+=OnRelocated;
        Industry.FoodTheft+=ReportFoodTheft;
        Industry.FoodShared+=RememberFoodAid;
        FreeWill.SurvivalInTransit=Industry.IsMigrating;
        Industry.Affinity=RememberedAffinity;
        foreach(var member in members)
        {
            if(!member.TryGetComponent<NpcIdentity>(out var identity))identity=member.gameObject.AddComponent<NpcIdentity>();
            identity.ConfigureCharacterSheet(member.Sheet.StableId,member.Sheet.CanonId,member.Sheet.Name,member.Sheet.Biography,member.Sheet.Settlement);
            // Register a durable mind before any activation; never re-register on a job change.
            if(!host.World.IsRegistered(identity.Id))host.World.Register(identity.Id,identity.Personality,Array.Empty<Relationship>());
            if(!member.TryGetComponent<CharacterActions>(out var actions))actions=member.gameObject.AddComponent<CharacterActions>();
            if(!member.TryGetComponent<Combatant>(out var actor))actor=member.gameObject.AddComponent<Combatant>();
            var role=member.Sheet.InitialOccupation;
            var location=member.Sheet.Settlement??"";
            var faction=role==PopulationOccupation.Bandit?"Bandit":location.Split('/')[0];
            if(actor.Actions==null)actor.ConfigurePopulation(actions,(role==PopulationOccupation.Guard||PopulationMilitaryPolicy.IsService(role))?CombatRank.Trained:
                role==PopulationOccupation.Bandit?CombatRank.Creep:CombatRank.Civilian,faction);
            actor.DamageReceived+=ReportDamage;
            if(!member.TryGetComponent<PopulationLife>(out var life))life=member.gameObject.AddComponent<PopulationLife>();
            life.Initialize(member,navigation,clock,Roster,animationLibrary,Government);
            life.SetFreeWill(FreeWill);
            life.Rescued+=RecordCivilianRescue;
            life.SetConstruction(Construction);
            life.SetIndustry(Industry);
            life.SetHousing(Housing);
            member.InitializePresentation();
            residency.Add(member.StableId,new Residency{Life=life,Actions=actions,State=new ResidentState
                {Id=member.StableId,Position=member.transform.position,Destination=member.transform.position,
                Rotation=member.transform.rotation,LastWorld=clock.WorldSeconds,NextTarget=0}});
        }
        performance=FindFirstObjectByType<Covenant.Performance.MobilePerformance>();
        Social=gameObject.AddComponent<PopulationConversations>();Social.Configure(this,host,members);
        Roster.CareerChanged+=RememberCareer;
        Covenant.Inventory.ItemContainer.ProtectedItemTaken+=ReportTheft;
        ReflectAssignments();
        initialPayload=Capture();
        save=WorldSaveService.Instance;
        if(save==null)save=new GameObject("Population World Save Service").AddComponent<WorldSaveService>();
        save.Register(this);
    }

    IEnumerator Start()
    {
        var wait=new WaitForSeconds(.25f);
        while(true)
        {
            // Death, employment and memory are world-state decisions, not visibility decisions.
            ObserveDeaths();
            Government.AdvanceTo((long)(clock.WorldSeconds/3600d));
            var journal=Covenant.Quests.QuestJournal.Instance;
            if(journal!=null)foreach(var impact in journal.TrustImpacts())
            {
                var giver=Roster.Sheets.FirstOrDefault(person=>person.StableId==impact.Giver);
                if(giver!=null&&!Roster.IsDead(impact.Giver))
                    Conversations.RecordTrust(host.World,impact.Giver,"CH001",giver.Settlement,QuestWorldClock.SimulationTimestamp.ToUnixTimeSeconds(),impact.Delta,"Quest outcome: "+impact.Outcome,impact.Receipt);
            }
            FreeWill.AdvanceTo((long)(clock.WorldSeconds/3600d),RememberedAffinity);
            if(journal!=null)foreach(var committed in journal.CivicImpacts())
            {
                var impact=committed.Impact;
                Government.SubmitReport(committed.Receipt,impact.Settlement,impact.Kind,"CH001",impact.Subject,impact.Witness);
            }
            if(successionRevision!=Roster.Revision)
            {
                Roster.FillVacancies();
                successionRevision=Roster.Revision;
            }
            ReflectAssignments();
            if(clock.Authoritative){Industry.Wildlife?.Advance(clock.WorldSeconds,playerTransform!=null?(Vector3?)playerTransform.position:null);Conversations.Advance(clock.WorldSeconds,host.World);Conversations.SpreadNews(clock.WorldSeconds,host.World,Roster,FreeWill);long h=(long)(clock.WorldSeconds/3600d); Industry.AdvanceTo(h);Construction.AdvanceTo(h);}
            AdvanceLogicalResidents(clock.WorldSeconds);
            if(clock.Authoritative)Industry.AdvanceHunts(clock.WorldSeconds);
            var view=Camera.main;
            if(view!=null)
            {
                // Frustum culling is native; enable the scene's baked occlusion data on the actual gameplay camera.
                if(!view.useOcclusionCulling)view.useOcclusionCulling=true;
                UpdateVegetation();
                var mode=Covenant.Core.GameLifecycle.Instance;
                if(mode==null||mode.Modes.AcceptsMovement)
                {navigation.Track(view.transform.position);Refresh(view);Industry.Wildlife?.Present(view.transform.position);}
            }
            yield return wait;
        }
    }

    void ObserveDeaths()
    {
        foreach(var member in members)
        {
            if(member==null||Roster.IsDead(member.Sheet.StableId))continue;
            var actor=member.GetComponent<Combatant>();
            // Defeat/surrender/escape alone are not death. A real zero-health condition is.
            if(actor!=null&&actor.Actions!=null&&!actor.Actions.Condition.Conscious)
            {
                ReportMissingResident(member);
                if(Roster.MarkDead(member.Sheet.StableId))Deactivate(member);
            }
        }
    }

    /// <summary>Explicit world/quest API for a confirmed death, including when streamed out.</summary>
    public bool MarkDead(string stableId)
    {
        var member=members.FirstOrDefault(m=>m.Sheet.StableId==stableId);
        if(member==null||Roster.IsDead(stableId))return false;
        ReportMissingResident(member);
        if(!Roster.MarkDead(stableId))return false;
        var actor=member.GetComponent<Combatant>();actor.Actions.Condition.Damage(actor.Health);
        actor.Resolve(CombatOutcome.Defeated);Deactivate(member);return true;
    }

    public int RememberedAffinity(string voter,string candidate)
    {
        if(host==null||!host.World.IsRegistered(voter))return 0;
        return Mathf.Clamp(Conversations.TrustOf(voter,candidate)+Mathf.RoundToInt(host.World.Infer(voter,candidate).Sum(f=>
            f.Kind==FactKind.Aid?20*f.Severity:f.Kind==FactKind.Harm||f.Kind==FactKind.Betrayal?-20*f.Severity:0)),-100,100);
    }
    static bool LineOfSight(PopulationMember witness,Combatant attacker,Combatant victim)
    {
        var start=witness.transform.position+Vector3.up*1.5f;
        var end=victim.transform.position+Vector3.up*1.2f;
        var delta=end-start;
        if(delta.sqrMagnitude>18*18)return false;
        if(delta.sqrMagnitude<.01f)return true;
        foreach(var hit in Physics.RaycastAll(start,delta.normalized,delta.magnitude,~0,QueryTriggerInteraction.Ignore))
        {
            if(hit.transform.IsChildOf(witness.transform)||hit.transform.IsChildOf(attacker.transform)||hit.transform.IsChildOf(victim.transform))continue;
            return false;
        }
        return true;
    }
    void ReportTheft(Covenant.Inventory.ItemContainer container,CharacterActions taker,string faction,string item,int count)
    {
        if(Government==null||container==null||taker==null||count<=0)return;
        var actor=taker.GetComponentInParent<Combatant>();if(actor==null)return;
        string id=actor.GetComponent<NpcIdentity>()?.Id;
        if(string.IsNullOrEmpty(id)&&(actor.GetComponentInParent<Covenant.Characters.PlayerMotionInput>()!=null||actor.CompareTag("Player")))id="CH001";
        if(string.IsNullOrEmpty(id))return;
        var witness=members.Where(m=>m.IsPresented&&m.Sheet.StableId!=id&&!Roster.IsDead(m.Sheet.StableId)&&
            m.GetComponent<Combatant>().Active&&(m.transform.position-container.transform.position).sqrMagnitude<=12*12&&
            (GovernmentCharter.Polity(m.Sheet.Settlement)==GovernmentCharter.Polity(faction)||(m.Sheet.Settlement??"").StartsWith(faction,StringComparison.Ordinal))&&
            LineOfSight(m,actor,actor)).OrderBy(m=>(m.transform.position-container.transform.position).sqrMagnitude).FirstOrDefault();
        if(witness!=null)Government.SubmitReport("theft:"+Guid.NewGuid(),witness.Sheet.Settlement,CivicIncidentKind.Theft,id,item,witness.Sheet.StableId);
    }
    void ReportMissingResident(PopulationMember member)
    {
        var id=member.Sheet.StableId;
        var role=Roster.OccupationOf(id);
        if(role==PopulationOccupation.Bandit)return;
        // Unattributed loss: a government may register a missing resident, never infer the killer.
        Government.SubmitReport("death:"+id,member.Sheet.Settlement,
            Roster.IsServing(id)||role==PopulationOccupation.Guard?CivicIncidentKind.ServiceDeath:CivicIncidentKind.CivilianDeath,"",id,"");
    }
    void ReportDamage(Combatant attacker,Combatant victim,float amount,bool killed)
    {
        if(Government==null||attacker==null||victim==null||amount<=0)return;
        var subject=victim.GetComponent<PopulationMember>();
        if(subject==null||subject.Sheet==null||Roster.OccupationOf(subject.Sheet.StableId)==PopulationOccupation.Bandit)return;
        var source=attacker.GetComponent<NpcIdentity>();
        string actor=source?.Id;
        if(string.IsNullOrEmpty(actor)&&(attacker.GetComponentInParent<Covenant.Characters.PlayerMotionInput>()!=null||attacker.CompareTag("Player")))actor="CH001";
        string id=subject.Sheet.StableId,town=subject.Sheet.Settlement;
        if(string.IsNullOrEmpty(actor)){if(killed)ReportMissingResident(subject);return;}
        // Surviving victims may report; a fatal hit requires another living local eyewitness.
        var witness=!killed&&LineOfSight(subject,attacker,attacker)?subject:members.Where(m=>m!=subject&&m.IsPresented&&
            m.Sheet.StableId!=actor&&m.Sheet.Settlement==town&&!Roster.IsDead(m.Sheet.StableId)&&
            m.GetComponent<Combatant>().Active&&LineOfSight(m,attacker,victim)&&LineOfSight(m,attacker,attacker))
            .OrderBy(m=>(m.transform.position-victim.transform.position).sqrMagnitude).FirstOrDefault();
        if(witness==null){if(killed)ReportMissingResident(subject);return;}
        var kind=killed?(Roster.IsServing(id)||Roster.OccupationOf(id)==PopulationOccupation.Guard?CivicIncidentKind.ServiceDeath:CivicIncidentKind.CivilianDeath):CivicIncidentKind.Assault;
        var receipt=killed?"death:"+id:"assault:"+actor+":"+id+":"+Government.Hour;
        if(!Government.SubmitReport(receipt,town,kind,actor,id,witness.Sheet.StableId))return;
        FreeWill.Influence(id,0,Mathf.Clamp01(amount/100f));
        var memoryId=Guid.NewGuid();
        host.World.Memory.Add(new Memory(memoryId,actor,witness.Sheet.StableId,town,DateTimeOffset.UnixEpoch.AddSeconds(clock.WorldSeconds),"Witnessed "+kind+" involving "+actor));
        host.World.Describe(witness.Sheet.StableId,new MemoryFact(memoryId,FactKind.Harm,actor,id,killed?1f:Mathf.Clamp01(amount/100f)));
    }

    void RememberConstruction(SettlementConstruction.Project project,string builder)
    {
        host.World.Memory.Add(new Memory(Guid.NewGuid(),builder,builder,project.Settlement,
            DateTimeOffset.UnixEpoch.AddSeconds(clock.WorldSeconds),"Completed a workshop at "+project.Settlement));
    }
    void RecordCivilianRescue(PopulationLife life,CivilianRescueEvidence evidence)
    {
        var member=life.GetComponent<PopulationMember>();
        if(member==null||Roster.IsDead(member.StableId))return;
        Conversations.Remember(host?.World,member.StableId,"CH001",member.Sheet.Settlement,clock.WorldSeconds,
            "Escape danger","Rescued",5,"Iren helped me escape danger.");
        if(!string.IsNullOrWhiteSpace(evidence.QuestTarget))
            Covenant.Quests.QuestEventBridge.Instance?.WorldEvent("rescue:"+evidence.ZoneId+":"+member.StableId,evidence.QuestTarget);
    }
    void RememberCareer(PopulationRoster.CareerEvent change)
    {
        // A career event is personal knowledge, not a replacement personality or another NPC's history.
        if(host==null || change.Reason=="initial" || change.Reason=="died")return;
        var sheet=members.First(m=>m.Sheet.StableId==change.Character).Sheet;
        var text=change.Reason=="appointed"?"Began work as "+change.Occupation:
            change.Reason=="left"?"Left work as "+change.Occupation:
            change.Reason=="retired"?"Retired from service as "+change.Occupation:
            change.Reason=="deserted"?"Deserted service as "+change.Occupation:
            change.Reason=="discharged"?"Discharged from service as "+change.Occupation:"Qualified for "+change.Occupation;
        host.World.Memory.Add(new Memory(Guid.NewGuid(),sheet.StableId,sheet.StableId,sheet.Settlement??"",DateTimeOffset.UnixEpoch.AddSeconds(clock.WorldSeconds),text));
    }

    void OnRelocated(string id,Vector3 destination)
    {
        var member=members.FirstOrDefault(m=>m.StableId==id);if(member==null||!residency.TryGetValue(id,out var entry))return;
        Deactivate(member);entry.State.Position=entry.State.Destination=destination;entry.State.NextTarget=0;entry.State.InteriorDestination=false;
        member.transform.position=destination;ReflectAssignments();
        host.World.Memory.Add(new Memory(Guid.NewGuid(),id,id,member.Sheet.Settlement,DateTimeOffset.UnixEpoch.AddSeconds(clock.WorldSeconds),"Relocated in search of sustenance to "+member.Sheet.Settlement));
    }
    void RememberFoodAid(string donor,string receiver,Covenant.Industry.Good good)
    {
        var sheet=Roster.SheetOf(receiver);if(sheet==null)return;
        var memory=Guid.NewGuid();host.World.Memory.Add(new Memory(memory,donor,receiver,sheet.Settlement,DateTimeOffset.UnixEpoch.AddSeconds(clock.WorldSeconds),"Received a portion of "+good+" from "+donor));
        host.World.Describe(receiver,new MemoryFact(memory,FactKind.Aid,donor,receiver,.2f));
        FreeWill.Influence(receiver,.05f,-.025f);
    }
    void ReportFoodTheft(string id,string settlement,string good,long at)
    {
        var thief=members.FirstOrDefault(m=>m.StableId==id);if(thief==null||!thief.IsPresented)return;
        var actor=thief.GetComponent<Combatant>();
        var witness=members.FirstOrDefault(m=>m!=thief&&m.IsPresented&&!Roster.IsDead(m.StableId)&&m.Sheet.Settlement==settlement&&LineOfSight(m,actor,actor));
        if(witness!=null)Government.SubmitReport("food-theft:"+id+":"+at,settlement,CivicIncidentKind.Theft,id,good,witness.StableId);
    }
    void ReflectAssignments()
    {
        if(reflectedRevision==Roster.Revision&&reflectedGovernment==Government.Revision)return;
        foreach(var member in members)
        {
            var id=member.Sheet.StableId;
            var identity=member.GetComponent<NpcIdentity>();identity.SetOccupation(Roster.OccupationOf(id).ToString());identity.SetHomeSettlement(member.Sheet.Settlement);
            var life=member.GetComponent<PopulationLife>();life.RefreshResidence();life.RefreshDuty();
        }
        reflectedRevision=Roster.Revision;reflectedGovernment=Government.Revision;
    }

    void Deactivate(PopulationMember member)
    {
        if(member.IsPresented&&residency.TryGetValue(member.StableId,out var entry))
        {CapturePresentedLocation(member,entry.State);entry.State.NextTarget=0;}
        if(host!=null)host.Unregister(member.GetComponent<NpcIdentity>());
        if(member.Presentation!=PopulationMember.MeshState.MemoryOnly)member.EvictPresentation();
        else if(member.gameObject.activeSelf)member.gameObject.SetActive(false);
    }

    void AdvanceLogicalResidents(double now)
    {
        if(!clock.Authoritative)return;
        if(resumeLogicalClock){resumeLogicalClock=false;foreach(var e in residency.Values){e.State.LastWorld=now;e.State.NextTarget=0;}return;}
        // Each abstract resident advances from its own LastWorld timestamp, so staggering work
        // changes presentation cadence without dropping elapsed simulation or bodily needs.
        int count=(members.Length+3)/4;
        for(int i=0;i<count;i++)
        {
            if(logicalCursor>=members.Length)logicalCursor=0;
            var member=members[logicalCursor++];
            if(!residency.TryGetValue(member.StableId,out var entry))continue;
            var state=entry.State;
            double elapsed=Math.Max(0,now-state.LastWorld);
            state.LastWorld=now;
            if(Roster.IsDead(member.StableId))continue;
            if(member.IsPresented)
            {
                state.Position=member.transform.position;state.Rotation=member.transform.rotation;
                continue; // live motor and CharacterActions own this resident while presented
            }
            if(elapsed<=0)continue;
            if(now>=state.NextTarget)
            {
                state.Destination=entry.Life.AbstractDestination(clock.Hour,out state.Resting,out state.InteriorDestination);
                state.NextTarget=now+300;
            }
            bool moving=false;
            if(!Industry.IsAway(member.StableId))
            {
                Vector3 target=state.Destination;target.y=state.Position.y;
                Vector3 delta=target-state.Position;
                if(delta.sqrMagnitude>.15f*.15f)
                {
                    state.Position=Vector3.MoveTowards(state.Position,target,(float)Math.Min(elapsed,86400)*1.45f/60f);
                    if(delta.sqrMagnitude>.01f)state.Rotation=Quaternion.LookRotation(delta);
                    moving=true;
                }
                if(state.InteriorDestination&&(state.Position-target).sqrMagnitude<=.15f*.15f)
                {state.Position=state.Destination;moving=false;}
                // Inactive transforms are identity anchors, not animated meshes. Existing worksite and
                // cargo logic can read this logical location without allocating a physical body.
                member.transform.SetPositionAndRotation(state.Position,state.Rotation);
            }
            entry.Actions?.AdvanceAbstract((float)Math.Min(elapsed,86400),moving,state.Resting&&!moving);
        }
    }

    void UpdateVegetation()
    {
        if(performance==null)performance=FindFirstObjectByType<Covenant.Performance.MobilePerformance>();
        var tier=WorldMeshRelevance.Tier(performance);
        if(tier==previousTier&&Time.time<nextVegetation)return;
        nextVegetation=Time.time+8;previousTier=tier;renderTerrains=Terrain.activeTerrains;
        foreach(var terrain in renderTerrains)WorldMeshRelevance.ApplyTreeBudget(terrain,tier);
    }

    void Refresh(Camera view)
    {
        float t=Time.time,dt=t-previousViewTime;
        Vector3 eye=view.transform.position;
        if(dt>.001f&&dt<1)eyeVelocity=Vector3.ClampMagnitude((eye-previousEye)/dt,12);
        else eyeVelocity=Vector3.zero;
        previousEye=eye;previousViewTime=t;
        Vector3 predicted=eye+eyeVelocity*2f;
        Vector3 player=playerTransform!=null?playerTransform.position:eye;
        var tier=WorldMeshRelevance.Tier(performance);
        int visibleCap=WorldMeshRelevance.VisibleBudget(tier);
        int reserve=WorldMeshRelevance.PreparedBudget(tier),totalCap=visibleCap+reserve;
        candidates.Clear();
        foreach(var member in members)
        {
            var entry=residency[member.StableId];
            bool grouped=entry.Life.InPlayerGroup;
            if(Roster.IsDead(member.StableId)||(Industry.IsAway(member.StableId)&&!grouped))
            {if(member.Presentation!=PopulationMember.MeshState.MemoryOnly)Deactivate(member);continue;}
            Vector3 pos=member.IsPresented?member.transform.position:entry.State.Position;
            var demand=WorldMeshRelevance.Evaluate(view,pos,player,predicted,radius);
            bool pinned=grouped||member.IsPresented&&(entry.Life.ConversationHeld||Social?.Busy(member.StableId)==true);
            if(demand.Prepare||pinned)entry.LastDemand=t;
            candidates.Add((member,demand,pinned));
        }
        // Preserve conversation participants, then choose screen-relevant residents; prepared capacity
        // is separate from the visible cap, not extra active AI.
        candidates.Sort((a,b)=>{
            int rank=(a.pinned?0:a.demand.Visible?1:2).CompareTo(b.pinned?0:b.demand.Visible?1:2);
            if(rank!=0)return rank;
            int priority=a.demand.Priority.CompareTo(b.demand.Priority);
            return priority!=0?priority:StringComparer.Ordinal.Compare(a.member.StableId,b.member.StableId);
        });
        var ordered=candidates;
        wantedVisible.Clear();
        foreach(var x in ordered)
        {
            if(wantedVisible.Count>=visibleCap)break;
            if(x.pinned||x.demand.Visible)wantedVisible.Add(x.member.StableId);
        }
        // Group members and conversations may exceed the visual budget. Their gameplay must not
        // disappear mid-interaction; ordinary residents continue through the abstract ledger.
        foreach(var x in ordered)if(x.pinned)wantedVisible.Add(x.member.StableId);
        totalCap=Mathf.Max(visibleCap,wantedVisible.Count)+reserve;
        wanted.Clear();wanted.UnionWith(wantedVisible);
        foreach(var x in ordered)
            if(x.demand.Prepare&&wanted.Count<totalCap)wanted.Add(x.member.StableId);
        int retained=0;
        foreach(var x in ordered)
        {
            var member=x.member;var entry=residency[member.StableId];
            if(member.Presentation==PopulationMember.MeshState.MemoryOnly)continue;
            if(!wanted.Contains(member.StableId))
            {
                // A small hysteresis window prevents thrashing when the camera crosses a boundary.
                if(!x.demand.Prepare&&t-entry.LastDemand<4f&&retained<totalCap){if(member.IsPresented){CapturePresentedLocation(member,entry.State);host.Unregister(member.GetComponent<NpcIdentity>());member.HidePresentation();}retained++;continue;}
                if(member.Presentation==PopulationMember.MeshState.Prepared&&!member.HasGeneratedMesh&&t-entry.PreparedAt<8f&&retained<totalCap){retained++;continue;}
                Deactivate(member);continue;
            }
            retained++;
            if(!wantedVisible.Contains(member.StableId)&&member.IsPresented)
            {
                entry.State.Position=member.transform.position;entry.State.Rotation=member.transform.rotation;
                host.Unregister(member.GetComponent<NpcIdentity>());member.HidePresentation();
            }
            if(wantedVisible.Contains(member.StableId)&&member.Presentation==PopulationMember.MeshState.Prepared)
            {
                // Rendering has no dependency on the asynchronous camera-local NavMesh.
                // Use a valid walkable projection where available; otherwise keep the logical ground point.
                Vector3 point=navigation.PresentationPosition(entry.State.Position,entry.State.AtInterior);
                member.transform.SetPositionAndRotation(point,entry.State.Rotation);
                entry.State.Position=point;
                host.Register(member.GetComponent<NpcIdentity>(),Array.Empty<Relationship>());
                member.ShowPresentation(x.demand.Lod);
            }
            else if(member.IsPresented)member.ShowPresentation(x.demand.Lod);
        }
        int built=0;
        foreach(var x in ordered)
        {
            if(built>=buildsPerTick||retained>=totalCap)break;
            var member=x.member;var entry=residency[member.StableId];
            if(!wanted.Contains(member.StableId)||member.Presentation!=PopulationMember.MeshState.MemoryOnly)continue;
            Vector3 point=navigation.PresentationPosition(entry.State.Position,entry.State.AtInterior);
            member.transform.SetPositionAndRotation(point,entry.State.Rotation);
            entry.PreparedAt=t;entry.LastDemand=t;member.PreparePresentation();built++;retained++;
            if(wantedVisible.Contains(member.StableId))
            {
                // Already in view: use the original UMA activation path immediately rather than
                // leave an invisible resident waiting on a second readiness condition.
                entry.State.Position=point;
                host.Register(member.GetComponent<NpcIdentity>(),Array.Empty<Relationship>());
                member.ShowPresentation(x.demand.Lod);
            }
        }
    }

    void CapturePresentedLocation(PopulationMember member,ResidentState state)
    {
        state.Position=member.transform.position;state.Rotation=member.transform.rotation;
        state.InteriorDestination=member.GetComponent<PopulationLife>()?.AtBuildingPoint()==true;
        if(state.InteriorDestination)state.Destination=state.Position;
    }

    ResidentState[] CaptureResidents()
    {
        foreach(var member in members)
        {
            var st=residency[member.StableId].State;
            if(member.IsPresented)CapturePresentedLocation(member,st);
            var actor=member.GetComponent<Combatant>();var c=actor.Actions.Condition;
            st.Health=c.Health;st.Stamina=c.Stamina;st.Hunger=c.Hunger;st.Thirst=c.Thirst;st.Fatigue=c.Fatigue;
            st.Outcome=actor.Outcome;st.Injury=actor.Injury;
            var life=member.GetComponent<PopulationLife>();
            st.InPlayerGroup=life!=null&&life.InPlayerGroup;
            st.GroupOrder=life!=null?life.GroupOrder:PopulationLife.CivilianOrder.None;
            st.GroupDestination=life!=null?life.GroupDestination:Vector3.zero;
            st.Rescue=life!=null?life.RescueEvidence:null;
        }
        return residency.Values.Select(x=>x.State).OrderBy(x=>x.Id,StringComparer.Ordinal).ToArray();
    }

    public string Capture(){ObserveDeaths();return JsonUtility.ToJson(new State{Conversations=Conversations.Capture(),Roster=Roster.Capture(),Government=Government.Capture(),Will=FreeWill.Capture(),Construction=Construction.Capture(),Industry=Industry.Capture(),Mind=ownsHost?host.World.Save():null,Residents=CaptureResidents(),Housing=Housing.Capture()});}
    public void Validate(string payload)
    {
        var state=JsonUtility.FromJson<State>(payload);
        if(state==null)throw new ArgumentException("Invalid population save");
        Roster.Validate(state.Roster);
        if(state.Will!=null)FreeWill.Validate(state.Will);
        Conversations.Validate(state.Conversations);Government.Validate(state.Government??initialGovernment);
        Construction.Validate(state.Construction);
        Industry.Validate(state.Industry,id=>Roster.SettlementInSnapshot(state.Roster,id));
        if(ownsHost){if(string.IsNullOrEmpty(state.Mind))throw new ArgumentException("Missing population mind");WorldMind.Load(state.Mind);}
        if(state.Residents!=null)
        {
            if(state.Residents.Length!=residency.Count||state.Residents.Any(x=>x==null||!residency.ContainsKey(x.Id)||
                !Enum.IsDefined(typeof(PopulationLife.CivilianOrder),x.GroupOrder)||
                float.IsNaN(x.GroupDestination.x)||float.IsNaN(x.GroupDestination.y)||float.IsNaN(x.GroupDestination.z)||
                float.IsInfinity(x.GroupDestination.x)||float.IsInfinity(x.GroupDestination.y)||float.IsInfinity(x.GroupDestination.z)||
                double.IsNaN(x.LastWorld)||double.IsInfinity(x.LastWorld)||float.IsNaN(x.Position.x)||float.IsNaN(x.Position.y)||float.IsNaN(x.Position.z)||
                float.IsInfinity(x.Position.x)||float.IsInfinity(x.Position.y)||float.IsInfinity(x.Position.z))||
                state.Residents.Select(x=>x.Id).Distinct().Count()!=residency.Count)throw new ArgumentException("Invalid logical resident state");
        }
    }
    public void Restore(string payload)
    {
        Validate(payload);
        var state=JsonUtility.FromJson<State>(payload);
        Roster.Restore(state.Roster);Housing.Restore(state.Housing);Conversations.Restore(state.Conversations);
        FreeWill.Restore(state.Will??new FreeWillController(Roster).Capture());
        Government.Restore(state.Government??initialGovernment);clock.ResumeReviewAt(Government.Hour);
        Construction.Restore(state.Construction);
        Industry.Restore(state.Industry);
        if(ownsHost)host.RestoreWorld(WorldMind.Load(state.Mind));
        var restoredResidents=state.Residents?.ToDictionary(x=>x.Id);
        foreach(var member in members)
        {
            Deactivate(member);
            var dead=Roster.IsDead(member.Sheet.StableId);
            var actor=member.GetComponent<Combatant>();
            if(restoredResidents!=null&&restoredResidents.TryGetValue(member.StableId,out var saved))
            {
                saved.LastWorld=clock.WorldSeconds;saved.NextTarget=0;
                residency[member.StableId].State=saved;
                member.transform.SetPositionAndRotation(saved.Position,saved.Rotation);
                actor.Actions.Condition.Restore(saved.Health,saved.Stamina,saved.Hunger,saved.Thirst,saved.Fatigue);
                actor.RestoreOutcome(saved.Outcome,saved.Injury);
            }
            else residency[member.StableId].State.LastWorld=clock.WorldSeconds;
            var groupState=residency[member.StableId].State;
            member.GetComponent<PopulationLife>()?.RestoreGroup(playerTransform,!dead&&restoredResidents!=null&&groupState.InPlayerGroup,groupState.GroupOrder,groupState.GroupDestination);
            var rescueLife=member.GetComponent<PopulationLife>();
            if(rescueLife!=null)rescueLife.RescueEvidence=restoredResidents!=null?groupState.Rescue??new CivilianRescueEvidence():new CivilianRescueEvidence();
            if(dead)
            {
                actor.Actions.Condition.Damage(actor.Health);
                actor.RestoreOutcome(CombatOutcome.Defeated,actor.Injury);
                Deactivate(member);
            }
            else if(!actor.Actions.Condition.Conscious)
            {
                // Loading an earlier living state is not resurrection during gameplay.
                actor.Actions.Condition.Restore(100,100,0,0,0);
                actor.RestoreOutcome(CombatOutcome.Active,0);
            }
            if(Industry.IsAway(member.Sheet.StableId)&&member.gameObject.activeSelf&&member.GetComponent<PopulationLife>()?.InPlayerGroup!=true)Deactivate(member);
        }
        resumeLogicalClock=true;reflectedRevision=-1;reflectedGovernment=-1;successionRevision=-1;ReflectAssignments();
    }

    void OnDestroy(){Industry?.Wildlife?.Dispose();Covenant.Inventory.ItemContainer.ProtectedItemTaken-=ReportTheft;if(members!=null)foreach(var member in members)if(member!=null){var a=member.GetComponent<Combatant>();if(a!=null)a.DamageReceived-=ReportDamage;}if(Roster!=null)Roster.CareerChanged-=RememberCareer;if(save!=null&&Roster!=null)save.Unregister(this);if(Construction!=null){Construction.Completed-=RememberConstruction;Construction.Dispose();}}
}
