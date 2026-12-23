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
    public PopulationRoster Roster { get; private set; }
    public string SaveKey=>"world:population-roster";
    public string DefaultPayload=>initialPayload;
    [Serializable] sealed class State { public PopulationRoster.Snapshot Roster; public string Mind; }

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
        members=members.Where(m=>m.Id!="CH001").ToArray(); // player protagonist is not a background job candidate
        Roster=new PopulationRoster(members.Select(m=>m.Sheet));
        foreach(var member in members)
        {
            var identity=member.GetComponent<NpcIdentity>()??member.gameObject.AddComponent<NpcIdentity>();
            identity.ConfigureCharacterSheet(member.Sheet.StableId,member.Sheet.CanonId,member.Sheet.Name,member.Sheet.Biography,member.Sheet.Settlement);
            // Register a durable mind before any activation; never re-register on a job change.
            if(!host.World.IsRegistered(identity.Id))host.World.Register(identity.Id,identity.Personality,Array.Empty<Relationship>());
            var actions=member.GetComponent<CharacterActions>()??member.gameObject.AddComponent<CharacterActions>();
            var actor=member.GetComponent<Combatant>()??member.gameObject.AddComponent<Combatant>();
            var role=member.Sheet.InitialOccupation;
            var location=member.Sheet.Settlement??"";
            var faction=role==PopulationOccupation.Bandit?"Bandit":location.Split('/')[0];
            if(actor.Actions==null)actor.ConfigurePopulation(actions,(role==PopulationOccupation.Guard||PopulationMilitaryPolicy.IsService(role))?CombatRank.Trained:
                role==PopulationOccupation.Bandit?CombatRank.Creep:CombatRank.Civilian,faction);
            var life=member.GetComponent<PopulationLife>()??member.gameObject.AddComponent<PopulationLife>();
            life.Initialize(member,navigation,clock,Roster,animationLibrary);
        }
        Roster.CareerChanged+=RememberCareer;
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
            if(successionRevision!=Roster.Revision)
            {
                Roster.FillVacancies();
                successionRevision=Roster.Revision;
            }
            ReflectAssignments();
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
            if(actor!=null&&actor.Actions!=null&&!actor.Actions.Condition.Conscious &&
                Roster.MarkDead(member.Sheet.StableId))
                Deactivate(member);
        }
    }

    /// <summary>Explicit world/quest API for a confirmed death, including when streamed out.</summary>
    public bool MarkDead(string stableId)
    {
        if(!Roster.MarkDead(stableId))return false;
        var member=members.First(m=>m.Sheet.StableId==stableId);
        var actor=member.GetComponent<Combatant>();actor.Actions.Condition.Damage(actor.Health);
        actor.Resolve(CombatOutcome.Defeated);Deactivate(member);return true;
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
        host.World.Memory.Add(new Memory(Guid.NewGuid(),sheet.StableId,sheet.StableId,sheet.Settlement??"",DateTimeOffset.UtcNow,text));
    }

    void ReflectAssignments()
    {
        if(reflectedRevision==Roster.Revision)return;
        foreach(var member in members)
        {
            var id=member.Sheet.StableId;
            member.GetComponent<NpcIdentity>().SetOccupation(Roster.OccupationOf(id).ToString());
            member.GetComponent<PopulationLife>().RefreshDuty();
        }
        reflectedRevision=Roster.Revision;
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
            if(Roster.IsDead(member.Sheet.StableId)||(member.transform.position-centre).sqrMagnitude>(radius+15)*(radius+15))
                Deactivate(member);
            else active++;
        }
        // Nearest eligible bodies first, with a best-effort 2:1 mix when a controlled
        // settlement has enough nearby serving personnel and civilians. Never force spawn.
        var nearby=members.Where(m=>!m.gameObject.activeSelf&&!Roster.IsDead(m.Sheet.StableId)&&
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

    public string Capture(){ObserveDeaths();return JsonUtility.ToJson(new State{Roster=Roster.Capture(),Mind=ownsHost?host.World.Save():null});}
    public void Validate(string payload)
    {
        var state=JsonUtility.FromJson<State>(payload);
        if(state==null)throw new ArgumentException("Invalid population save");
        Roster.Validate(state.Roster);
        if(ownsHost){if(string.IsNullOrEmpty(state.Mind))throw new ArgumentException("Missing population mind");WorldMind.Load(state.Mind);}
    }
    public void Restore(string payload)
    {
        Validate(payload);
        var state=JsonUtility.FromJson<State>(payload);
        Roster.Restore(state.Roster);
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
        }
        reflectedRevision=-1;successionRevision=-1;ReflectAssignments();
    }

    void OnDestroy(){if(Roster!=null)Roster.CareerChanged-=RememberCareer;if(save!=null&&Roster!=null)save.Unregister(this);}
}
