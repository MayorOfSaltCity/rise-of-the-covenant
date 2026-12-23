using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Covenant.Characters.Actions;
using Covenant.Combat;
using Covenant.Integration;
using Covenant.Persistence;
using Covenant.Quests;
using Covenant.WorldMemory;
using UnityEngine;

/// <summary>The roster lives for the whole world, independently of camera-local UMA streaming.</summary>
public sealed class PopulationStreamer : MonoBehaviour, IOptionalSaveParticipant
{
    [SerializeField, Min(10)] float radius = 70;
    [SerializeField, Min(1)] int maxActive = 30;
    [SerializeField, Min(1)] int buildsPerTick = 2;
    [SerializeField] PopulationAnimationLibrary animationLibrary;
    PopulationMember[] members;
    PopulationNavigation navigation;
    PopulationClock clock;
    NpcWorldHost host;
    WorldSaveService save;
    bool ownsHost;
    int reflectedRevision=-1, successionRevision=-1;
    string initialPayload;
    public FreeWillController FreeWill { get; private set; }
    public PopulationRoster Roster { get; private set; }
    public GovernmentSimulation Government { get; private set; }
    public SettlementConstruction Construction { get; private set; }
    public SettlementIndustry Industry { get; private set; }
    public RuntimeSupplyContracts Contracts {get;private set;}
    public WorldMind Mind=>host?.World;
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
    }

    GovernmentSimulation.Snapshot initialGovernment;
    int reflectedGovernment=-1;
    public string SaveKey=>"world:population-roster";
    public string DefaultPayload=>initialPayload;
    [Serializable] sealed class State { public PopulationRoster.Snapshot Roster; public string Mind; public GovernmentSimulation.Snapshot Government; public FreeWillController.Snapshot Will; public SettlementConstruction.State Construction; public SettlementIndustry.Snapshot Industry; }

    void Awake()
    {
        save=WorldSaveService.Instance;
        if(save==null)save=new GameObject("Population World Save Service").AddComponent<WorldSaveService>();
        var authoritative=FindFirstObjectByType<QuestWorldClock>();
        if(authoritative==null)
        {
            var clockRoot=new GameObject("Authoritative world clock");clockRoot.SetActive(false);clockRoot.transform.SetParent(transform,false);
            authoritative=clockRoot.AddComponent<QuestWorldClock>();authoritative.AdvanceWorld(9*3600);clockRoot.SetActive(true);
        }
        authoritative.EnsureRegistered();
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
        foreach(var protagonist in members.Where(m=>m.Id=="CH001")) { if(!protagonist.TryGetComponent<IrenPlayer>(out var player))player=protagonist.gameObject.AddComponent<IrenPlayer>(); player.Configure(protagonist,animationLibrary); protagonist.gameObject.SetActive(true); }
        members=members.Where(m=>m.Id!="CH001").ToArray(); // player protagonist is not a background job candidate
        Roster=new PopulationRoster(members.Select(m=>m.Sheet));
        var world=GameObject.Find("Trivium World");
        var places=world==null?Array.Empty<string>():world.transform.Cast<Transform>().Where(t=>t.name.StartsWith("C0",StringComparison.Ordinal))
            .SelectMany(t=>t.Cast<Transform>().Select(site=>t.name+"/"+site.name)).ToArray();
        FreeWill=new FreeWillController(Roster);
        Government=new GovernmentSimulation(Roster,affinity:RememberedAffinity,settlements:places);
        initialGovernment=Government.Capture();
        Construction=new SettlementConstruction(Roster,FreeWill,navigation,world!=null?world.transform:null,members);
        Construction.Completed+=RememberConstruction;
        Industry=new SettlementIndustry(Roster,FreeWill,Construction,navigation,world!=null?world.transform:null,members);
        Construction.IndustryBusy=Industry.BusyThisHour;
        Contracts=new RuntimeSupplyContracts(Roster,Industry);
        var journal=QuestJournal.Instance;
        if(journal==null)
        {
            var questRoot=new GameObject("World quests");questRoot.SetActive(false);questRoot.transform.SetParent(transform,false);
            journal=questRoot.AddComponent<QuestJournal>();journal.ConfigureRuntime(Contracts.Definitions,authoritative);
            if(QuestEventBridge.Instance==null)questRoot.AddComponent<QuestEventBridge>();
            questRoot.SetActive(true);
        }
        else {journal.ConfigureRuntime(Contracts.Definitions,authoritative);if(QuestEventBridge.Instance==null)journal.gameObject.AddComponent<QuestEventBridge>();}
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
            life.SetConstruction(Construction);
            life.SetIndustry(Industry);
            if(!member.TryGetComponent<NpcConversationEndpoint>(out var endpoint))endpoint=member.gameObject.AddComponent<NpcConversationEndpoint>();
            endpoint.Configure(this,member);
        }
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
            FreeWill.AdvanceTo((long)(clock.WorldSeconds/3600d),RememberedAffinity);
            var journal=Covenant.Quests.QuestJournal.Instance;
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
            if(clock.Authoritative){long h=(long)(clock.WorldSeconds/3600d); Industry.AdvanceTo(h);Construction.AdvanceTo(h);}
            var view=Camera.main;
            if(view!=null){navigation.Track(view.transform.position);Refresh(view.transform.position);}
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

    int RememberedAffinity(string voter,string candidate)
    {
        if(host==null||!host.World.IsRegistered(voter))return 0;
        return Mathf.RoundToInt(host.World.Infer(voter,candidate).Sum(f=>
            f.Kind==FactKind.Aid?20*f.Severity:f.Kind==FactKind.Harm||f.Kind==FactKind.Betrayal?-20*f.Severity:0));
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
        var witness=members.Where(m=>m.gameObject.activeInHierarchy&&m.Sheet.StableId!=id&&!Roster.IsDead(m.Sheet.StableId)&&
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
        if(subject==null||subject.Sheet==null)return;
        if(attacker.GetComponent<IrenPlayer>()!=null)
        {
            if(killed)QuestEventBridge.Instance?.Defeated(subject.Sheet.StableId,subject.Sheet.StableId);
            else FreeWill.RespondToPlayerAttack(subject.Sheet.StableId,(int)victim.Rank>=(int)CombatRank.Trained);
        }
        if(Roster.OccupationOf(subject.Sheet.StableId)==PopulationOccupation.Bandit)return;
        var source=attacker.GetComponent<NpcIdentity>();
        string actor=source?.Id;
        if(string.IsNullOrEmpty(actor)&&(attacker.GetComponentInParent<Covenant.Characters.PlayerMotionInput>()!=null||attacker.CompareTag("Player")))actor="CH001";
        string id=subject.Sheet.StableId,town=subject.Sheet.Settlement;
        if(string.IsNullOrEmpty(actor)){if(killed)ReportMissingResident(subject);return;}
        // Surviving victims may report; a fatal hit requires another living local eyewitness.
        var witness=!killed&&LineOfSight(subject,attacker,attacker)?subject:members.Where(m=>m!=subject&&m.gameObject.activeInHierarchy&&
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

    void ReflectAssignments()
    {
        if(reflectedRevision==Roster.Revision&&reflectedGovernment==Government.Revision)return;
        foreach(var member in members)
        {
            var id=member.Sheet.StableId;
            member.GetComponent<NpcIdentity>().SetOccupation(Roster.OccupationOf(id).ToString());
            member.GetComponent<PopulationLife>().RefreshDuty();
        }
        reflectedRevision=Roster.Revision;reflectedGovernment=Government.Revision;
    }

    void Deactivate(PopulationMember member)
    {
        if(host!=null)host.Unregister(member.GetComponent<NpcIdentity>());
        if(member.gameObject.activeSelf)member.gameObject.SetActive(false);
    }

    void Refresh(Vector3 centre)
    {
        int active=0,built=0;
        foreach(var member in members)
        {
            if(!member.gameObject.activeSelf)continue;
            if(Roster.IsDead(member.Sheet.StableId)||Industry.IsAway(member.Sheet.StableId)||(member.transform.position-centre).sqrMagnitude>(radius+15)*(radius+15))
                Deactivate(member);
            else active++;
        }
        // Nearest eligible bodies first, with a best-effort 2:1 mix when a controlled
        // settlement has enough nearby serving personnel and civilians. Never force spawn.
        var nearby=members.Where(m=>!m.gameObject.activeSelf&&!Roster.IsDead(m.Sheet.StableId)&&!Industry.IsAway(m.Sheet.StableId)&&
            (m.transform.position-centre).sqrMagnitude<=radius*radius)
            .OrderBy(m=>(m.transform.position-centre).sqrMagnitude).ToList();
        while(nearby.Count>0&&built<buildsPerTick&&active<maxActive)
        {
            var member=nearby[0];
            string town=member.Sheet.Settlement;
            if(PopulationMilitaryPolicy.IsService(PopulationMilitaryPolicy.ServiceRole(town)))
            {
                var visible=members.Where(m=>m.gameObject.activeSelf&&m.Sheet.Settlement==town&&
                    Roster.OccupationOf(m.Sheet.StableId)!=PopulationOccupation.Bandit).ToArray();
                int service=visible.Count(m=>Roster.IsServing(m.Sheet.StableId));
                bool preferService=service<PopulationMilitaryPolicy.PersonnelPerCivilian*(visible.Length-service+1);
                member=nearby.FirstOrDefault(m=>m.Sheet.Settlement==town&&
                    Roster.OccupationOf(m.Sheet.StableId)!=PopulationOccupation.Bandit&&Roster.IsServing(m.Sheet.StableId)==preferService)??member;
            }
            nearby.Remove(member);
            host.Register(member.GetComponent<NpcIdentity>(),Array.Empty<Relationship>());
            member.gameObject.SetActive(true);
            active++;built++;
        }
    }

    public string Capture(){ObserveDeaths();return JsonUtility.ToJson(new State{Roster=Roster.Capture(),Government=Government.Capture(),Will=FreeWill.Capture(),Construction=Construction.Capture(),Industry=Industry.Capture(),Mind=ownsHost?host.World.Save():null});}
    public void Validate(string payload)
    {
        var state=JsonUtility.FromJson<State>(payload);
        if(state==null)throw new ArgumentException("Invalid population save");
        Roster.Validate(state.Roster);
        if(state.Will!=null)FreeWill.Validate(state.Will);
        Government.Validate(state.Government??initialGovernment);
        Construction.Validate(state.Construction);
        Industry.Validate(state.Industry);
        if(ownsHost){if(string.IsNullOrEmpty(state.Mind))throw new ArgumentException("Missing population mind");WorldMind.Load(state.Mind);}
    }
    public void Restore(string payload)
    {
        Validate(payload);
        var state=JsonUtility.FromJson<State>(payload);
        Roster.Restore(state.Roster);
        FreeWill.Restore(state.Will??new FreeWillController(Roster).Capture());
        Government.Restore(state.Government??initialGovernment);clock.ResumeReviewAt(Government.Hour);
        Construction.Restore(state.Construction);
        Industry.Restore(state.Industry);
        if(ownsHost)host.RestoreWorld(WorldMind.Load(state.Mind));
        foreach(var member in members)
        {
            var dead=Roster.IsDead(member.Sheet.StableId);
            var actor=member.GetComponent<Combatant>();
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
            if(Industry.IsAway(member.Sheet.StableId)&&member.gameObject.activeSelf)Deactivate(member);
        }
        reflectedRevision=-1;reflectedGovernment=-1;successionRevision=-1;ReflectAssignments();
    }

    void OnDestroy(){Covenant.Inventory.ItemContainer.ProtectedItemTaken-=ReportTheft;if(members!=null)foreach(var member in members)if(member!=null){var a=member.GetComponent<Combatant>();if(a!=null)a.DamageReceived-=ReportDamage;}if(Roster!=null)Roster.CareerChanged-=RememberCareer;if(save!=null&&Roster!=null)save.Unregister(this);if(Construction!=null){Construction.Completed-=RememberConstruction;Construction.Dispose();}Contracts?.Dispose();}
}
