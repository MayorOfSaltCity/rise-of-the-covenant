using System;
using System.Linq;
using Covenant.Characters;
using Covenant.Characters.Actions;
using Covenant.Integration;
using Covenant.Combat;
using UnityEngine;

/// <summary>Connects the existing routine, autonomy and character motor to streamed UMA inhabitants.
/// The roster owns employment; animations follow task and race, never clothing.</summary>
public sealed class PopulationLife : MonoBehaviour, INpcActivityExecutor, INpcActivityTick, IConsumableSource
{
    PopulationMember member;
    Combatant cachedCombatant;
    Combatant Actor { get { if(cachedCombatant==null)cachedCombatant=GetComponent<Combatant>();return cachedCombatant; } }
    FreeWillController freeWill;
    AttackDefinition fist, armedStrike;
    AttackController voluntaryAttack;
    public void SetFreeWill(FreeWillController controller){freeWill=controller;}
    SettlementConstruction construction;
    SettlementIndustry industry;
    PopulationHousing housing;
    public void SetHousing(PopulationHousing director){housing=director;}
    bool TryHomePoint(BuildingInterior.Activity activity,out Vector3 point)
    {
        point=default;
        return housing!=null&&housing.TryHome(member.StableId,out var residence,out int bed)&&
            residence.TryPoint(activity,member.StableId,out point,activity==BuildingInterior.Activity.Sleep?bed:-1);
    }
    bool TryWorkPoint(Transform anchor,out Vector3 point)
    {
        point=default;
        var interior=BuildingInterior.On(anchor);
        return interior!=null&&interior.TryPoint(BuildingInterior.Activity.Work,member.StableId,out point);
    }
    // Used when presentation streams out or a save captures an indoor resident.
    public bool AtBuildingPoint()
    {
        bool Near(Vector3 point)=>Vector3.Distance(transform.position,point)<=1.4f;
        if(TryHomePoint(BuildingInterior.Activity.Sleep,out var bed)&&Near(bed))return true;
        if(TryHomePoint(BuildingInterior.Activity.Eat,out var meal)&&Near(meal))return true;
        if(industry!=null)
        {
            if(industry.UsesBuildingWorkPoint(member.StableId)&&industry.TryGetWorksite(member.StableId,out var work,out _)&&Near(work))return true;
            if(industry.TryTaproomPoint(member.StableId,out var tavern)&&Near(tavern))return true;
            if(industry.SurvivalUsesBuildingPoint(member.StableId)&&industry.TrySurvivalTarget(member.StableId,out var shop)&&Near(shop))return true;
        }
        return TryWorkPoint(workingLandmark,out var station)&&Near(station);
    }
    bool Evening=>clock!=null&&clock.Hour>=18&&clock.Hour<21;
    Transform SocialPoint()=>points.Find(Evening?"Evening":"Public")??points.Find("Public");
    bool industryWorking;
    public bool IndustryWorking=>industryWorking;
    public void SetIndustry(SettlementIndustry director){industry=director;}
    bool constructionWorking;
    int constructionRevision=-1;
    float constructionRetry;
    Vector3 constructionTarget,constructionBuilding;
    public void SetConstruction(SettlementConstruction director){construction=director;}
    IrenInteraction playerContact;
    Transform playerContactAnchor;
    public bool TryApproachPlayer(IrenInteraction player)
    {
        if(player==null||!configured||points==null||navigation==null||HasShelterRoute||
            freeWill?.Get(member.Sheet.StableId)?.Action==FreeWillController.Intent.Fight)return false;
        Vector3 delta=transform.position-player.transform.position;delta.y=0;
        if(delta.sqrMagnitude<.01f)delta=player.transform.forward;
        Vector3 desired=player.transform.position+delta.normalized*1.55f;
        if(!navigation.TryReachable(transform.position,desired,out var reachable))return false;
        playerContact=player;playerContactAnchor=Anchor("PlayerConversation",reachable);return true;
    }
    public void HoldPlayerConversation(IrenInteraction player){playerContact=player;playerContactAnchor=null;}
    public void EndPlayerConversation(IrenInteraction player)
    {if(playerContact==player){playerContact=null;playerContactAnchor=null;}}
    public enum CivilianOrder { None, Follow, Wait, Hide, Flee }
    public bool InPlayerGroup { get; private set; }
    public CivilianOrder GroupOrder { get; private set; }
    public Vector3 GroupDestination=>groupDestination;
    public void RestoreGroup(Transform leader,bool joined,CivilianOrder order,Vector3 destination)
    {
        InPlayerGroup=joined;GroupOrder=joined?order:CivilianOrder.None;
        groupLeader=joined?leader:null;groupDestination=destination;groupAnchor=null;groupRetry=0;
    }
    public CivilianRescueEvidence RescueEvidence=new CivilianRescueEvidence();
    public event Action<PopulationLife,CivilianRescueEvidence> Rescued;
    void ObserveRescue()
    {
        var actor=Actor;
        if(actor==null||!actor.Active)return;
        bool threatened=freeWill?.Get(member.StableId)?.Action==FreeWillController.Intent.Fight;
        foreach(var zone in CivilianDangerZone.ActiveZones)
            if(RescueEvidence.Observe(zone,transform.position,InPlayerGroup,true,threatened,Time.deltaTime))
            {
                Rescued?.Invoke(this,RescueEvidence);
                break;
            }
    }
    Transform groupLeader;
    Vector3 groupDestination;
    float groupRetry;
    Transform groupAnchor;
    // Shared objectives must be supplied by the actual activity/quest system, not inferred from proximity.
    string sharedActivity,sharedDestination;
    string groupActivity,groupObjective;
    bool groupRescue;
    float groupSafeSince=-1;
    public void SetSharedObjective(string activity,string destination)
    {sharedActivity=activity;sharedDestination=destination;}
    public bool TrySharedObjective(out string activity,out string destination)
    {
        activity=sharedActivity;destination=sharedDestination;
        if(!string.IsNullOrEmpty(activity)&&!string.IsNullOrEmpty(destination))return true;
        var travel=industry?.TravelObjective(member.StableId);
        if(!string.IsNullOrEmpty(travel)){activity="travel";destination=travel;return true;}
        var quest=Covenant.Quests.QuestJournal.Instance?.SharedObjectiveFor(member.StableId);
        if(!string.IsNullOrEmpty(quest)){activity="quest";destination=quest;return true;}
        if(industry!=null&&industry.IsHunting(member.StableId)){activity="hunting";destination=member.Sheet.Settlement;return true;}
        if(workingLandmark!=null&&(current==NpcActivity.Work||current==NpcActivity.Travel)&&workingLandmark.name.IndexOf("fish",StringComparison.OrdinalIgnoreCase)>=0)
        {activity="fishing";destination=workingLandmark.name;return true;}
        return false;
    }
    public bool CanJoinGroup(Transform leader,string activity=null,string destination=null,int trust=0)
    {
        if(!configured||leader==null||member==null||freeWill?.Get(member.StableId)?.Action==FreeWillController.Intent.Fight)return false;
        if(ServingWatch)return government!=null&&government.Charters.Any(c=>c.Seat==member.Sheet.Settlement&&government.Holder(c.Id)=="CH001");
        bool rescue=CivilianDangerZone.Unsafe(transform.position);
        bool shared=!string.IsNullOrWhiteSpace(activity)&&!string.IsNullOrWhiteSpace(destination)&&TrySharedObjective(out var actualActivity,out var actualDestination)&&string.Equals(actualActivity,activity,StringComparison.OrdinalIgnoreCase)&&string.Equals(actualDestination,destination,StringComparison.Ordinal);
        if(!rescue&&!shared)return false;
        return freeWill!=null&&freeWill.SharedActivityWillingness(member.StableId,"CH001",rescue?"rescue":activity,trust,rescue ? .2f : 0f)>=0;
    }
    public bool RequestGroupOrder(Transform leader, CivilianOrder order, bool release=false,string activity=null,string destination=null,int trust=0)
    {
        if(release){InPlayerGroup=false;GroupOrder=CivilianOrder.None;groupLeader=null;groupAnchor=null;groupActivity=groupObjective=null;groupRescue=false;groupSafeSince=-1;return true;}
        if(!configured||leader==null||freeWill?.Get(member.StableId)?.Action==FreeWillController.Intent.Fight)return false;
        if((!InPlayerGroup||ServingWatch)&&!CanJoinGroup(leader,activity,destination,trust))return false;
        if(!InPlayerGroup){groupActivity=activity;groupObjective=destination;groupRescue=!ServingWatch&&CivilianDangerZone.Unsafe(transform.position);groupSafeSince=-1;}
        InPlayerGroup=true;groupLeader=leader;GroupOrder=order;groupDestination=transform.position;groupAnchor=null;groupRetry=0;
        return true;
    }
    public bool GroupArrived(Vector3 destination,float radius)
    {
        if(!InPlayerGroup||groupLeader==null)return false;
        if((groupLeader.position-destination).sqrMagnitude>radius*radius)return false;
        foreach(var companion in FindObjectsByType<PopulationLife>(FindObjectsSortMode.None))
            if(companion.InPlayerGroup&&companion.groupLeader==groupLeader&&companion.groupActivity==groupActivity&&companion.groupObjective==groupObjective&&
                (companion.transform.position-destination).sqrMagnitude>radius*radius)return false;
        return (transform.position-destination).sqrMagnitude<=radius*radius;
    }
    Vector3 FormationPoint()
    {
        var companions=FindObjectsByType<PopulationLife>(FindObjectsSortMode.None)
            .Where(x=>x.InPlayerGroup&&x.groupLeader==groupLeader&&x.GroupOrder==CivilianOrder.Follow&&x.member!=null)
            .OrderBy(x=>x.member.StableId,StringComparer.Ordinal).ToArray();
        int index=Array.IndexOf(companions,this);
        if(index<0)index=0;
        int row=index/2+1;
        float side=index%2==0?-1f:1f;
        Vector3 forward=groupLeader.forward;forward.y=0;
        if(forward.sqrMagnitude<.01f)forward=Vector3.forward;
        forward.Normalize();
        Vector3 right=Vector3.Cross(Vector3.up,forward);
        return groupLeader.position-forward*(row*2.4f)+right*(side*1.15f);
    }
    RoutineSlot GroupDuty(RoutineSlot fallback)
    {
        if(!InPlayerGroup)return fallback;
        bool finished=groupLeader==null;
        if(groupRescue)
        {
            if(CivilianDangerZone.Unsafe(transform.position))groupSafeSince=-1;
            else if(groupSafeSince<0)groupSafeSince=Time.time;
            else if(Time.time-groupSafeSince>=5)finished=true;
        }
        else if(!string.IsNullOrEmpty(groupActivity))
        {
            if(!TrySharedObjective(out var activity,out var destination)||activity!=groupActivity||destination!=groupObjective)finished=true;
        }
        if(ServingWatch&&!CanJoinGroup(groupLeader))finished=true;
        if(finished){RequestGroupOrder(groupLeader,CivilianOrder.None,true);return fallback;}
        if(GroupOrder==CivilianOrder.None)return fallback;
        // Companions retain their real work/travel itinerary; Iren accompanies them rather than diverting their task.
        if(GroupOrder==CivilianOrder.Follow&&!groupRescue&&!string.IsNullOrEmpty(groupActivity)&&groupActivity!="travel")return fallback;
        if(GroupOrder==CivilianOrder.Wait)return new RoutineSlot{Activity=NpcActivity.Idle};
        Vector3 desired=groupDestination;
        if(GroupOrder==CivilianOrder.Follow)
        {
            desired=FormationPoint();
        }
        if(GroupOrder==CivilianOrder.Hide||GroupOrder==CivilianOrder.Flee)
        {
            if(groupAnchor==null&&Time.time>=groupRetry)
            {
                groupRetry=Time.time+1;
                if(GroupOrder==CivilianOrder.Flee&&CivilianDangerZone.TryFindEscape(transform.position,candidate=>navigation.TryReachable(transform.position,candidate,out var point)?(Vector3?)point:null,out var escape))
                    groupAnchor=Anchor("CivilianGroup",escape);
                for(int i=0;groupAnchor==null&&i<12;i++)
                {
                    float a=i*Mathf.PI/6;
                    Vector3 candidate=transform.position+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*(GroupOrder==CivilianOrder.Hide?6:18);
                    if(GroupOrder==CivilianOrder.Flee&&CivilianDangerZone.Unsafe(candidate))continue;
                    if(GroupOrder==CivilianOrder.Hide&&!Physics.Linecast(groupLeader.position+Vector3.up,candidate+Vector3.up,~0,QueryTriggerInteraction.Ignore))continue;
                    if(navigation.TryReachable(transform.position,candidate,out var safe)){groupAnchor=Anchor("CivilianGroup",safe);break;}
                }
            }
            if(groupAnchor==null||Vector3.Distance(transform.position,groupAnchor.position)<1.5f)return new RoutineSlot{Activity=NpcActivity.Idle};
            return new RoutineSlot{Activity=NpcActivity.Travel,Destination=groupAnchor};
        }
        if(Vector3.Distance(transform.position,desired)<1.5f)return new RoutineSlot{Activity=NpcActivity.Idle};
        if(Time.time>=groupRetry){groupRetry=Time.time+.5f;if(navigation.TryReachable(transform.position,desired,out var reachable)||navigation.TryReachable(transform.position,groupLeader.position-groupLeader.forward*2f,out reachable))groupAnchor=Anchor("CivilianGroup",reachable);else groupAnchor=null;}
        return new RoutineSlot{Activity=NpcActivity.Travel,Destination=groupAnchor};
    }
    Transform shelterAnchor;
    double shelterUntil;
    public bool SeekShelter(Transform shelter,double until)
    {
        if(shelter==null||points==null||navigation==null)return false;
        var interior=BuildingInterior.On(shelter);
        Vector3 destination;
        if(interior==null||!interior.TryPoint(BuildingInterior.Activity.Shelter,member.StableId,out var shelterPoint)||
            !navigation.TryReachableInterior(transform.position,shelterPoint,out destination))
            if(!Point(shelter,7,6,out destination))return false;
        shelterAnchor=Anchor("EmergencyShelter",destination);shelterUntil=until;return true;
    }
    public bool AtShelter=>shelterAnchor!=null&&(transform.position-shelterAnchor.position).sqrMagnitude<9;
    public bool HasShelterRoute=>shelterAnchor!=null&&clock!=null&&clock.WorldSeconds<shelterUntil;
    RoutineSlot OverrideDuty(RoutineSlot slot)
    {
        constructionWorking=false;industryWorking=false;
        var p=freeWill?.Get(member.Sheet.StableId);
        if(p==null||points==null)return slot;
        if(HasShelterRoute&&p.Action!=FreeWillController.Intent.Fight)return new RoutineSlot{Activity=NpcActivity.Travel,Destination=shelterAnchor};
        if(playerContact!=null&&p.Action!=FreeWillController.Intent.Fight)
        {
            if(playerContact.IsConversingWith(member))
                return new RoutineSlot{Activity=NpcActivity.Idle,Destination=null};
            if(playerContact.HasIncoming(member)&&playerContactAnchor!=null)
                return new RoutineSlot{Activity=NpcActivity.Travel,Destination=playerContactAnchor};
            playerContact=null;playerContactAnchor=null;
        }
        if(p.Action==FreeWillController.Intent.Survival&&industry!=null)
        {
            var activity=industry.SurvivalActivity(member.StableId);
            if(activity==SettlementIndustry.SurvivalAction.Eat||activity==SettlementIndustry.SurvivalAction.Drink)
            {
                // Eat/drink at a reachable nearby home table when practical; survival must
                // never wait for a distant house or an inaccessible interior.
                Transform meal=null;
                if(TryHomePoint(BuildingInterior.Activity.Eat,out var dining)&&
                    Vector3.Distance(transform.position,dining)<=8&&
                    navigation.TryReachableInterior(transform.position,dining,out var mealPoint))
                    meal=Anchor("HomeMeal",mealPoint);
                return new RoutineSlot{Activity=activity==SettlementIndustry.SurvivalAction.Eat?NpcActivity.Eat:NpcActivity.Drink,Destination=meal};
            }
            if(industry.TrySurvivalTarget(member.StableId,out var desiredSurvival))
            {
                var destination=points.Find("Survival");
                if(destination==null||!survivalRouteValid||survivalRouteRevision!=navigation.Revision||
                    (survivalTarget-desiredSurvival).sqrMagnitude>1)
                {
                    destination=null;
                    if(Time.time>=nextSurvivalRoute)
                    {
                        nextSurvivalRoute=Time.time+2;survivalTarget=desiredSurvival;
                        survivalRouteRevision=navigation.Revision;
                        survivalRouteValid=industry.SurvivalUsesBuildingPoint(member.StableId)?
                            navigation.TryReachableInterior(transform.position,desiredSurvival,out var reachable):
                            navigation.TryReachable(transform.position,desiredSurvival,out reachable);
                        if(survivalRouteValid)destination=Anchor("Survival",reachable);
                    }
                }
                return new RoutineSlot{Activity=NpcActivity.Travel,Destination=destination};
            }
            return new RoutineSlot{Activity=NpcActivity.Idle};
        }
        survivalRouteValid=false;
        if(InPlayerGroup&&p.Action!=FreeWillController.Intent.Fight){var groupSlot=GroupDuty(slot);if(!ReferenceEquals(groupSlot,slot))return groupSlot;}
        if(ServingWatch&&!Fighting&&separationAnchor!=null&&Time.time<separationUntil)
            return new RoutineSlot{Activity=NpcActivity.Guard,Destination=separationAnchor};
        switch(p.Action)
        {
            case FreeWillController.Intent.Break:return new RoutineSlot{Activity=NpcActivity.Rest,Destination=points.Find("Public")};
            case FreeWillController.Intent.Socialise:return new RoutineSlot{Activity=NpcActivity.Socialise,Destination=SocialPoint()};
            case FreeWillController.Intent.ReturnHome:return new RoutineSlot{Activity=NpcActivity.Rest,Destination=points.Find("Home")};
        }
        string id=member.Sheet.StableId;
        if(p.Action!=FreeWillController.Intent.Duty||(slot?.Activity!=NpcActivity.Work&&industry?.HasAssignedWork(id)!=true))return slot;
        if(industry!=null&&industry.IsCarrier(id))
        {
            Transform dispatch=null;
            if(industry.TryGetDeparture(id,out var exit))
            {
                dispatch=points.Find("IndustryDispatch");
                if(dispatch==null||constructionRevision!=navigation.Revision||(exit-constructionTarget).sqrMagnitude>.25f)
                {
                    dispatch=null;
                    if(Time.time>=constructionRetry)
                    {
                        constructionRetry=Time.time+2;
                        if(navigation.TryReachable(transform.position,exit,out var reachable))
                        {
                            dispatch=Anchor("IndustryDispatch",reachable);
                            constructionRevision=navigation.Revision;constructionTarget=exit;
                        }
                    }
                }
            }
            return new RoutineSlot{Activity=NpcActivity.Travel,Destination=dispatch};
        }
        Vector3 desired=default;
        bool industrial=industry!=null&&industry.TryGetWorksite(id,out desired,out constructionBuilding);
        if(!industrial)
        {
            if(construction==null||!construction.TryGetWorksite(id,out desired,out constructionBuilding))return slot;
        }
        var point=points.Find(industrial?"Industry":"Construction");
        if(point==null||constructionRevision!=navigation.Revision||(desired-constructionTarget).sqrMagnitude>.25f)
        {
            if(Time.time<constructionRetry)return slot;
            constructionRetry=Time.time+2;
            bool interior=industrial&&industry.UsesBuildingWorkPoint(id);
            if(!(interior?navigation.TryReachableInterior(transform.position,desired,out var reachable):
                navigation.TryReachable(transform.position,desired,out reachable)))return slot;
            point=Anchor(industrial?"Industry":"Construction",reachable);constructionRevision=navigation.Revision;constructionTarget=desired;
        }
        constructionWorking=!industrial;industryWorking=industrial;
        return new RoutineSlot{Activity=NpcActivity.Work,Destination=point};
    }
    Covenant.Characters.MotionIntent? VoluntaryFight(){var p=freeWill?.Get(member.Sheet.StableId);if(p==null||p.Action!=FreeWillController.Intent.Fight){if(voluntaryAttack!=null&&voluntaryAttack.Busy)voluntaryAttack.Cancel();return null;}var actor=GetComponent<Combatant>();if(actor==null||!actor.Active)return null;Combatant opponent=null;int count=Physics.OverlapSphereNonAlloc(transform.position,18,watchBuffer);for(int i=0;i<count;i++){var candidate=watchBuffer[i].GetComponentInParent<Combatant>();if(candidate!=null&&candidate.Active&&(candidate.GetComponent<NpcIdentity>()?.Id==p.Opponent||(p.Opponent=="CH001"&&candidate.CompareTag("Player")))){opponent=candidate;break;}}if(opponent==null)return null;var d=opponent.transform.position-transform.position;d.y=0;if(d.sqrMagnitude>2.25f){if(navigation.TryReachable(transform.position,opponent.transform.position,out var next)){var step=next-transform.position;return new Covenant.Characters.MotionIntent(new Vector2(step.x,step.z).normalized,false,false,false);}return default(Covenant.Characters.MotionIntent);}if(d.sqrMagnitude>.01f)transform.rotation=Quaternion.LookRotation(d);if(voluntaryAttack==null){voluntaryAttack=GetComponent<AttackController>();if(voluntaryAttack==null)voluntaryAttack=gameObject.AddComponent<AttackController>();}if(fist==null){fist=ScriptableObject.CreateInstance<AttackDefinition>();fist.Damage=5;fist.Reach=1.3f;fist.Radius=.35f;}if(armedStrike==null){armedStrike=ScriptableObject.CreateInstance<AttackDefinition>();armedStrike.Damage=18;armedStrike.Reach=1.8f;armedStrike.Radius=.45f;armedStrike.Stamina=12;armedStrike.Windup=.35f;armedStrike.Recovery=.65f;armedStrike.Penetration=.15f;}voluntaryAttack.ConfigurePopulation(actor,opponent,!p.Armed);if(!voluntaryAttack.Busy&&(p.Armed||opponent.Health>10))voluntaryAttack.Begin(p.Armed?armedStrike:fist);return default(Covenant.Characters.MotionIntent);}

    PopulationNavigation navigation;
    PopulationClock clock;
    Vector3 home,authoredHome;
    string currentResidence;
    Vector3 survivalTarget;
    float nextSurvivalRoute;
    bool survivalRouteValid;
    int survivalRouteRevision=-1;
    PopulationOccupation role;
    string landmark;
    PopulationRoster roster;
    GovernmentSimulation government;
    MilitaryStandingOrder order;
    int orderRevision=-1;
    public MilitaryStandingOrder StandingOrder=>order;
    PopulationRoster.Vacancy duty;
    PopulationAnimationLibrary library;
    readonly PopulationAnimationDriver animationDriver=new PopulationAnimationDriver();
    Transform points;
    CharacterMotion motion;
    CharacterActions actions;
    NpcRoutine routine;
    NpcAutonomy autonomy;
    int revision = -1, seed;
    float retry, speed, lastPositionTime;
    float lastAnimationTime,nextAnimationTime;
    Vector3 previousPosition;
    NpcActivity current = NpcActivity.Idle;
    bool configured, warned;
    float nextActivityMove;
    Transform workingLandmark;
    Vector3 workBase, socialBase;
    public bool HasLocomotion => animationDriver.Ready;
    public bool HasRoutine => configured;
    public string Activity => current.ToString();

    public void Initialize(PopulationMember person, PopulationNavigation nav, PopulationClock time,
        PopulationRoster jobs,PopulationAnimationLibrary clips,GovernmentSimulation governing=null)
    {
        member=person;navigation=nav;clock=time;roster=jobs;library=clips;government=governing;home=authoredHome=transform.position;currentResidence=person.Sheet.Settlement;
        unchecked{seed=17;foreach(char ch in member.Sheet.StableId)seed=seed*31+ch;}
        landmark=person.Sheet.HomeLandmark;
        RefreshDuty();
    }

    public void RefreshResidence()
    {
        if(member==null||member.Sheet.Settlement==currentResidence)return;
        currentResidence=member.Sheet.Settlement;
        home=currentResidence==member.Sheet.AuthoredSettlement?authoredHome:industry?.ResidencePoint(currentResidence)??transform.position;
        landmark=currentResidence==member.Sheet.AuthoredSettlement?member.Sheet.HomeLandmark:null;orderRevision=-1;
        if(motion!=null)motion.enabled=false;animationDriver.Dispose();configured=false;retry=0;nextSurvivalRoute=0;survivalRouteValid=false;
    }
    public void RefreshDuty()
    {
        if(roster==null||member==null)return;
        var next=roster.JobOf(member.Sheet.StableId);
        var nextRole=next?.Occupation??PopulationOccupation.None;
        bool serving=nextRole==PopulationOccupation.Guard||PopulationMilitaryPolicy.IsService(nextRole);
        int nextOrderRevision=serving?government?.OrderRevision(member.Sheet.Settlement)??0:0;
        if(ReferenceEquals(duty,next)&&role==nextRole&&orderRevision==nextOrderRevision)return;
        duty=next;role=nextRole;orderRevision=nextOrderRevision;
        order=serving?government?.OrderFor(member.Sheet.Settlement)??MilitaryStandingOrder.RoutinePatrol:MilitaryStandingOrder.RoutinePatrol;
        landmark=duty?.Landmark??(member.Sheet.Settlement==member.Sheet.AuthoredSettlement?member.Sheet.HomeLandmark:null);
        if(motion!=null)motion.enabled=false;
        animationDriver.Dispose();configured=false;retry=0;current=NpcActivity.Idle;
    }

    public bool ConversationHeld=>playerContact!=null&&(playerContact.HasIncoming(member)||playerContact.IsConversingWith(member));
    public void PausePresentation(){if(motion!=null)motion.enabled=false;animationDriver.Dispose();configured=false;}
    public void ResumePresentation(){configured=false;retry=0;previousPosition=transform.position;lastPositionTime=Time.time;}
    // The abstract resident follows the same authored home / work / public destinations. Physical
    // pathfinding begins only when the body is materialised; no offscreen NavMesh is allocated.
    public Vector3 AbstractDestination(float hour,out bool resting)=>AbstractDestination(hour,out resting,out _);
    public Vector3 AbstractDestination(float hour,out bool resting,out bool interior)
    {
        interior=false;
        var intent=freeWill?.Get(member.Sheet.StableId)?.Action??FreeWillController.Intent.Duty;
        if(InPlayerGroup&&groupLeader!=null&&intent!=FreeWillController.Intent.Survival&&intent!=FreeWillController.Intent.Fight&&GroupOrder!=CivilianOrder.None)
        {resting=GroupOrder!=CivilianOrder.Follow;return GroupOrder==CivilianOrder.Follow?groupLeader.position:transform.position;}
        if(intent==FreeWillController.Intent.Survival)
        {
            resting=false;
            if(industry!=null&&industry.TrySurvivalTarget(member.StableId,out var survival))
            {interior=industry.SurvivalUsesBuildingPoint(member.StableId);return survival;}
            return transform.position;
        }
        var settlement=Settlement();
        bool guard=PopulationOccupationProfiles.For(role).Patrol;
        resting=intent==FreeWillController.Intent.ReturnHome||intent==FreeWillController.Intent.Break||(!guard&&(hour<6||hour>=21));
        if(resting&&intent!=FreeWillController.Intent.Break)
        {if(TryHomePoint(BuildingInterior.Activity.Sleep,out var bed)){interior=true;return bed;}return home;}
        if(intent==FreeWillController.Intent.Fight)return transform.position; // existing offscreen fight ledger owns the encounter
        if(industry!=null&&industry.TryGetDeparture(member.StableId,out var exit))return exit;
        if(intent==FreeWillController.Intent.Duty&&industry!=null&&industry.TryGetWorksite(member.StableId,out var worksite,out _))
        {interior=industry.UsesBuildingWorkPoint(member.StableId);return worksite;}
        if(intent==FreeWillController.Intent.Duty&&construction!=null&&construction.TryGetWorksite(member.StableId,out var buildsite,out _))return buildsite;
        bool social=intent==FreeWillController.Intent.Socialise||intent==FreeWillController.Intent.Break||(!guard&&(hour<7||hour>=10&&hour<11||hour>=13&&hour<14||hour>=18&&hour<21));
        if(social&&hour>=18&&hour<21&&industry!=null&&industry.TryTaproomPoint(member.StableId,out var taproom))
        {interior=true;return taproom;}
        Transform anchor=social?Landmark(settlement,"market","well","square","hall","gate"):Work(settlement);
        if(!social&&TryWorkPoint(anchor,out var station)){interior=true;return station;}
        if(anchor==null)return home;
        Vector3 direction=home-anchor.position;direction.y=0;
        if(direction.sqrMagnitude<.01f)direction=Vector3.forward;
        float reach=4;
        var rs=anchor.GetComponentsInChildren<Renderer>();
        if(rs.Length>0){var b=rs[0].bounds;foreach(var r in rs)b.Encapsulate(r.bounds);reach=Mathf.Clamp(Mathf.Max(b.extents.x,b.extents.z)+2,4,18);}
        return anchor.position+direction.normalized*reach;
    }
    void OnEnable()
    {
        if(member==null)return;
        retry=Time.time;previousPosition=transform.position;lastPositionTime=Time.time;
    }

    void Update()
    {
        if(member==null||!member.IsPresented||roster.IsDead(member.Sheet.StableId))return;
        ObserveRescue();
        var actor=Actor;
        if(actor!=null&&!actor.Active){if(motion!=null)motion.enabled=false;animationDriver.Dispose();configured=false;return;}
        // Appearance may stream in after navigation. Missing clips do not disable an NPC's ability to route.
        var humanoid=member.HumanoidAnimator;
        bool animated=animationDriver.Ensure(humanoid,library,member.Sheet,seed,member.AvatarRevision);
        if(!animated&&!warned&&member.HasGeneratedMesh&&member.AvatarRevision>0&&member.AnyAnimator!=null)
        {var candidate=humanoid??member.AnyAnimator;var clips=library!=null?library.For(member.Sheet):null;
            string reason=candidate.avatar==null?"avatar missing":!candidate.avatar.isValid?"avatar invalid":!candidate.avatar.isHuman?"avatar not humanoid":library==null?"Resources/PopulationAnimationLibrary missing":clips==null?"sex-specific clip set missing":clips.idle==null?"idle clip missing":clips.walk==null?"walk clip missing":!clips.idle.humanMotion?"idle clip not humanoid":!clips.walk.humanMotion?"walk clip not humanoid":"animation graph unavailable";
            Debug.LogWarning("Population animation not ready: "+reason+"; "+member.Sheet.StableId,this);warned=true;}
        if(navigation!=null&&navigation.Ready&&clock!=null&&Time.time>=retry&&(!configured||revision!=navigation.Revision))
        {
            retry=Time.time+1.5f;ConfigureRoutine();
        }
        var velocity=motion!=null&&motion.enabled?motion.Velocity:Vector3.zero;velocity.y=0;
        speed=Mathf.Lerp(speed,velocity.magnitude,1-Mathf.Exp(-Time.deltaTime*9));
        if(animated&&Time.time>=nextAnimationTime)
        {
            float delta=lastAnimationTime>0?Mathf.Min(.25f,Time.time-lastAnimationTime):Time.deltaTime;
            lastAnimationTime=Time.time;
            nextAnimationTime=Time.time+(member.VisualLod>0&&!ConversationHeld&&!InPlayerGroup?1f/15f:0);
            animationDriver.Tick(speed,Task(),delta);
        }
        if(motion!=null&&Time.time-lastPositionTime>5f)
        {
            if(configured&&speed<.03f&&current==NpcActivity.Travel&&(transform.position-previousPosition).sqrMagnitude<.03f)
                configured=false;
            lastPositionTime=Time.time;previousPosition=transform.position;
        }
    }

    float nextSocialSearch;
    PopulationLife socialPartner;
    PopulationMotionTask Task()
    {
        if(!configured)return PopulationMotionTask.None;
        if(playerContact!=null&&playerContact.IsConversingWith(member)&&freeWill?.Get(member.Sheet.StableId)?.Action!=FreeWillController.Intent.Fight)
        {
            var face=playerContact.transform.position-transform.position;face.y=0;
            if(face.sqrMagnitude>.02f)transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(face),Time.deltaTime*180);
            return PopulationMotionTask.Listen;
        }
        if(current==NpcActivity.Guard)return PopulationMotionTask.Observe;
        if(current==NpcActivity.Socialise)
        {
            // Only talk when a nearby resident is actually socialising; alternate speaker/listener.
            if(Time.time>=nextSocialSearch)
            {
                nextSocialSearch=Time.time+.25f;
                socialPartner=null;
                var neighbours=Physics.OverlapSphereNonAlloc(transform.position,3f,socialBuffer);
                for(int i=0;i<neighbours;i++)
                {
                    var other=socialBuffer[i].GetComponentInParent<PopulationLife>();
                    if(other==null||other==this||other.current!=NpcActivity.Socialise||!other.configured)continue;
                    if(socialPartner==null||string.CompareOrdinal(other.member.Sheet.StableId,socialPartner.member.Sheet.StableId)<0)socialPartner=other;
                }
            }
            var partner=socialPartner;
            if(partner==null||!partner.isActiveAndEnabled||!partner.member.IsPresented||!partner.configured||partner.current!=NpcActivity.Socialise||(partner.transform.position-transform.position).sqrMagnitude>9f)return PopulationMotionTask.Observe;
            var face=partner.transform.position-transform.position;face.y=0;
            if(face.sqrMagnitude>.02f)transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(face),Time.deltaTime*180);
            bool first=string.CompareOrdinal(member.Sheet.StableId,partner.member.Sheet.StableId)<0;
            return first==((Mathf.FloorToInt(Time.time/6)&1)==0)?PopulationMotionTask.Speak:PopulationMotionTask.Listen;
        }
        if(current==NpcActivity.Work&&constructionWorking)return PopulationMotionTask.GroundRepair;
        if(current==NpcActivity.Work&&industryWorking)return industry?.UsesBuildingWorkPoint(member.StableId)==true||industry?.IsGatheringWork(member.StableId)==true?
            PopulationMotionTask.None:role==PopulationOccupation.Miner?PopulationMotionTask.Mining:PopulationMotionTask.GroundRepair;
        if(current!=NpcActivity.Work||duty==null||workingLandmark==null)return PopulationMotionTask.None;
        return PopulationOccupationProfiles.For(role).At(workingLandmark.name);
    }
    readonly Collider[] socialBuffer=new Collider[16];
    readonly Collider[] watchBuffer=new Collider[32];

    Transform Settlement()
    {
        if(navigation.World==null)return null;
        if(!string.IsNullOrEmpty(member.Sheet.Settlement))
            return navigation.World.Find(member.Sheet.Settlement); // never work in the wrong settlement
        Transform best=null; float nearest=float.PositiveInfinity;
        // Existing settlements are under C01 ... C06. Never choose terrain or a different region by arbitrary names.
        foreach(Transform civ in navigation.World)
        {
            if(!civ.name.StartsWith("C0"))continue;
            foreach(Transform settlement in civ)
                foreach(Transform building in settlement)
                {
                    var delta=building.position-home; delta.y=0;
                    if(delta.sqrMagnitude<nearest){nearest=delta.sqrMagnitude;best=settlement;}
                }
        }
        return best;
    }

    Transform Landmark(Transform settlement, params string[] terms)
    {
        if(settlement==null)return null;
        foreach(string term in terms)
        {
            if(string.IsNullOrEmpty(term))continue;
            Transform best=null;float nearest=float.PositiveInfinity;
            foreach(Transform building in settlement)
            {
                if(building.name.IndexOf(term,StringComparison.OrdinalIgnoreCase)<0)continue;
                var delta=building.position-home;delta.y=0;
                if(delta.sqrMagnitude<nearest){nearest=delta.sqrMagnitude;best=building;}
            }
            if(best!=null)return best;
        }
        return null;
    }

    Transform Work(Transform settlement)
    {
        if(settlement==null)return null;
        if(PopulationOccupationProfiles.For(role).Patrol&&role!=PopulationOccupation.Bandit)
        {
            Transform requested=null;
            if(order==MilitaryStandingOrder.HoldCheckpoints)requested=Landmark(settlement,"city gates","gate","watchtower","customs post","garrison","guard hall");
            else if(order==MilitaryStandingOrder.ProtectAssembly)requested=Landmark(settlement,"assembly hall","council hall","market","well");
            else if(order==MilitaryStandingOrder.InvestigateReports)requested=Landmark(settlement,"guard hall","court","detention","watchtower");
            if(requested!=null)return requested;
        }
        if(duty!=null&&duty.StationIndex>=0&&duty.StationIndex<settlement.childCount)
        {
            var station=settlement.GetChild(duty.StationIndex);
            if(station.name==duty.Landmark)return station;
        }
        if(!string.IsNullOrEmpty(landmark))
            return settlement.Find(landmark)??Landmark(settlement,landmark);
        return PopulationWorkplaces.Find(settlement,role,home);
    }

    bool Point(Transform anchor, int salt, float radius, out Vector3 result)
    {
        Vector3 centre=anchor!=null?anchor.position:home;
        float reach=radius;
        if(anchor!=null)
        {
            var rs=anchor.GetComponentsInChildren<Renderer>();
            if(rs.Length>0){var b=rs[0].bounds;foreach(var r in rs)b.Encapsulate(r.bounds);centre=b.center;centre.y=anchor.position.y;reach=Mathf.Clamp(Mathf.Max(b.extents.x,b.extents.z)+2,3,18);}
        }
        // Deterministic different approaches to the same place. Only complete navigable routes qualify.
        for(int i=0;i<16;i++)
        {
            float angle=(seed%360+salt*83+i*137.5f)*Mathf.Deg2Rad;
            var desired=centre+new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*(reach+i*.45f);
            var delta=desired-home;delta.y=0;
            if(delta.sqrMagnitude<16 || delta.sqrMagnitude>55*55)continue;
            if(navigation.TryReachable(transform.position,desired,out result))return true;
        }
        result=default;return false;
    }

    void ConfigureRoutine()
    {
        var settlement=Settlement();
        var workAnchor=Work(settlement);
        workingLandmark=null;
        var publicAnchor=Landmark(settlement,"market","well","square","hall","gate");
        Vector3 work;
        if(workAnchor!=null&&((TryWorkPoint(workAnchor,out var insideWork)&&navigation.TryReachableInterior(transform.position,insideWork,out work))||
            Point(workAnchor,1,9,out work)))workingLandmark=workAnchor;
        else if(!Point(null,1,9,out work))return;
        if(!Point(publicAnchor,2,15,out var social) && !Point(null,2,15,out social))social=work;
        Vector3 rest;
        if(!(TryHomePoint(BuildingInterior.Activity.Sleep,out var bed)&&navigation.TryReachableInterior(transform.position,bed,out rest))&&
            !navigation.TryReachable(transform.position,home,out rest))rest=work;
        Vector3 evening=social;
        if(industry!=null&&industry.TryTaproomPoint(member.StableId,out var taproom)&&
            navigation.TryReachableInterior(transform.position,taproom,out var dinner))evening=dinner;
        if(points==null){points=new GameObject(name+" routine anchors").transform;points.SetParent(navigation.transform,false);}
        workBase=work;socialBase=social;
        var workPoint=Anchor("Work",work);
        var socialPoint=Anchor("Public",social);
        var eveningPoint=Anchor("Evening",evening);
        var restPoint=Anchor("Home",rest);
        bool guard=PopulationOccupationProfiles.For(role).Patrol;
        var workActivity=duty==null?NpcActivity.Idle:NpcActivity.Work;
        float offset=Mathf.Abs(seed%25)*.025f;
        RoutineSlot Slot(float hour,NpcActivity action,Transform destination)=>new(){StartHour=hour+offset,Activity=action,Destination=destination};
        var slots=guard?new[]{Slot(0,NpcActivity.Guard,workPoint),Slot(4,NpcActivity.Guard,socialPoint),Slot(7,NpcActivity.Guard,workPoint),
            Slot(9,NpcActivity.Guard,socialPoint),Slot(12,NpcActivity.Guard,workPoint),Slot(15,NpcActivity.Guard,socialPoint),Slot(19,NpcActivity.Guard,workPoint),Slot(22,NpcActivity.Guard,socialPoint)}
            :new[]{Slot(0,NpcActivity.Sleep,restPoint),Slot(6,NpcActivity.Travel,socialPoint),Slot(7,workActivity,workPoint),
            Slot(10,NpcActivity.Socialise,socialPoint),Slot(11,workActivity,workPoint),Slot(13,NpcActivity.Rest,socialPoint),
            Slot(14,workActivity,workPoint),Slot(18,NpcActivity.Socialise,eveningPoint),Slot(21,NpcActivity.Sleep,restPoint)};
        // Orders are operational: a checkpoint holds an anchor, reinforcement patrols alternate
        // between public and work areas, and relief/stand-down restores rest and social duties.
        if(guard&&role!=PopulationOccupation.Bandit)
        {
            if(HoldsPost)
                slots=new[]{Slot(0,NpcActivity.Guard,workPoint)};
            else if(order==MilitaryStandingOrder.InvestigateReports)
                slots=new[]{Slot(0,NpcActivity.Guard,workPoint),Slot(6,NpcActivity.Guard,socialPoint),Slot(12,NpcActivity.Guard,workPoint),Slot(18,NpcActivity.Guard,socialPoint)};
            else if(order==MilitaryStandingOrder.ReinforcedPatrol)
                slots=new[]{Slot(0,NpcActivity.Guard,workPoint),Slot(3,NpcActivity.Guard,socialPoint),Slot(6,NpcActivity.Guard,workPoint),Slot(9,NpcActivity.Guard,socialPoint),Slot(12,NpcActivity.Guard,workPoint),Slot(15,NpcActivity.Guard,socialPoint),Slot(18,NpcActivity.Guard,workPoint),Slot(21,NpcActivity.Guard,socialPoint)};
            else if(order==MilitaryStandingOrder.StandDown)
                slots=new[]{Slot(0,NpcActivity.Sleep,restPoint),Slot(8,NpcActivity.Guard,workPoint),Slot(12,NpcActivity.Rest,socialPoint),Slot(15,NpcActivity.Guard,workPoint),Slot(19,NpcActivity.Socialise,socialPoint)};
        }
        if(member.Sheet.CanonId=="CH010")slots=new[]{Slot(0,NpcActivity.Idle,restPoint)}; // detained official remains at authored home
        if(motion==null||actions==null||routine==null||autonomy==null)
        {
            // Unity objects can compare equal to null while still holding a managed
            // reference in the Editor. Never use ?? to add missing components.
            if(!TryGetComponent<CharacterController>(out var motor))motor=gameObject.AddComponent<CharacterController>();
            motor.height=1.8f;motor.radius=.30f;motor.center=new Vector3(0,.9f,0);motor.stepOffset=.32f;motor.slopeLimit=45;
            if(!TryGetComponent<CharacterActions>(out actions))actions=gameObject.AddComponent<CharacterActions>();
            if(!TryGetComponent<NpcRoutine>(out routine))routine=gameObject.AddComponent<NpcRoutine>();
            if(!TryGetComponent<NpcAutonomy>(out autonomy))autonomy=gameObject.AddComponent<NpcAutonomy>();
            if(!TryGetComponent<CharacterMotion>(out motion))motion=gameObject.AddComponent<CharacterMotion>();
            motion.SetSource(autonomy);
        }
        routine.Configure(clock,slots);autonomy.Configure(routine,actions,this);autonomy.OverrideRoutine=OverrideDuty;autonomy.VoluntaryCombat=VoluntaryFight;
        autonomy.ConversationHold=()=>playerContact!=null&&playerContact.IsConversingWith(member);
        configured=true;revision=navigation.Revision;current=NpcActivity.Travel;motion.enabled=true;
    }

    Transform Anchor(string key,Vector3 position)
    {
        var point=points.Find(key);
        if(point==null){point=new GameObject(key).transform;point.SetParent(points,false);}
        point.position=position;return point;
    }

    public void Begin(NpcActivity value)
    {
        current=value;
        nextActivityMove=Time.time+(order==MilitaryStandingOrder.ReinforcedPatrol?3:8)+Mathf.Abs(seed%9);
        if(value==NpcActivity.Rest || value==NpcActivity.Sleep)actions.Rest(value==NpcActivity.Sleep);
    }
    bool HoldsPost => (order==MilitaryStandingOrder.HoldCheckpoints||order==MilitaryStandingOrder.ProtectAssembly)&&Mathf.Abs(seed%4)==0;
    const float PatrolCrowdRadius=40f;
    bool CanSeePatrol(PopulationLife other)
    {
        var origin=transform.position+Vector3.up*1.5f;
        var delta=other.transform.position+Vector3.up*1.5f-origin;
        foreach(var hit in Physics.RaycastAll(origin,delta.normalized,delta.magnitude,~0,QueryTriggerInteraction.Ignore))
            if(!hit.transform.IsChildOf(transform)&&!hit.transform.IsChildOf(other.transform))return false;
        return true;
    }
    float separationUntil, nextCrowdCheck;
    Transform separationAnchor;
    bool ServingWatch => role==PopulationOccupation.Guard||PopulationMilitaryPolicy.IsService(role);
    bool Fighting => freeWill?.Get(member.StableId)?.Action==FreeWillController.Intent.Fight;
    bool TryDispersePatrol()
    {
        if(!ServingWatch||order==MilitaryStandingOrder.StandDown||Fighting||Time.time<nextCrowdCheck)return false;
        nextCrowdCheck=Time.time+3;
        var nearby=new System.Collections.Generic.List<PopulationLife>{this};
        foreach(var collider in Physics.OverlapSphere(transform.position,PatrolCrowdRadius,~0,QueryTriggerInteraction.Ignore))
        {
            var other=collider.GetComponentInParent<PopulationLife>();
            if(other==null||other.member==null||!other.configured||other.member.Sheet.Settlement!=member.Sheet.Settlement)continue;
            if(other.Fighting&&CanSeePatrol(other))return false; // allow reinforcement around an active fight
            if(other.ServingWatch&&other.current==NpcActivity.Guard&&Time.time>=other.separationUntil&&!nearby.Contains(other)&&CanSeePatrol(other))nearby.Add(other);
        }
        if(nearby.Count<3)return false;
        nearby.Sort((a,b)=>string.CompareOrdinal(a.member.StableId,b.member.StableId));
        if(nearby[0]!=this)return false;
        var first=nearby[nearby.Count-2];var second=nearby[nearby.Count-1];
        var centre=transform.position;
        for(int i=0;i<12;i++)
        {
            float angle=(seed%360+i*137.5f)*Mathf.Deg2Rad;
            var direction=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
            var desired=centre+direction*(PatrolCrowdRadius+5);
            var lateral=Vector3.Cross(Vector3.up,direction)*1.2f;
            if(!first.navigation.TryReachable(first.transform.position,desired+lateral,out var a)||
               !second.navigation.TryReachable(second.transform.position,desired-lateral,out var b))continue;
            if((a-centre).sqrMagnitude<900||(b-centre).sqrMagnitude<900||(a-b).sqrMagnitude>16)continue;
            bool occupied=false;
            foreach(var c in Physics.OverlapSphere((a+b)*.5f,PatrolCrowdRadius,~0,QueryTriggerInteraction.Ignore))
            {
                var guard=c.GetComponentInParent<PopulationLife>();
                if(guard!=null&&guard!=first&&guard!=second&&guard.ServingWatch){occupied=true;break;}
            }
            if(occupied)continue;
            first.separationAnchor=first.Anchor("PatrolSeparation",a);
            second.separationAnchor=second.Anchor("PatrolSeparation",b);
            first.separationUntil=second.separationUntil=Time.time+90;
            return true;
        }
        return false;
    }
    bool ObservePersonOfInterest()
    {
        if(government==null||(role!=PopulationOccupation.Guard&&!PopulationMilitaryPolicy.IsService(role))||
            order==MilitaryStandingOrder.StandDown)return false;
        int count=Physics.OverlapSphereNonAlloc(transform.position,12,watchBuffer,~0,QueryTriggerInteraction.Ignore);
        for(int i=0;i<count;i++)
        {
            var target=watchBuffer[i].GetComponentInParent<Covenant.Combat.Combatant>();
            if(target==null||target.gameObject==gameObject||!target.Active)continue;
            string id=target.GetComponent<NpcIdentity>()?.Id;
            if(string.IsNullOrEmpty(id)&&(target.GetComponentInParent<Covenant.Characters.PlayerMotionInput>()!=null||target.CompareTag("Player")))id="CH001";
            if(string.IsNullOrEmpty(id)||!government.IsPersonOfInterest(member.Sheet.Settlement,id))continue;
            var delta=target.transform.position-transform.position;delta.y=0;
            if(delta.sqrMagnitude<.01f)continue;
            // Require sight, not global knowledge or perfect tracking.
            var from=transform.position+Vector3.up*1.5f;
            var ray=target.transform.position+Vector3.up*1.2f-from;
            bool blocked=false;
            foreach(var hit in Physics.RaycastAll(from,ray.normalized,ray.magnitude,~0,QueryTriggerInteraction.Ignore))
                if(!hit.transform.IsChildOf(transform)&&!hit.transform.IsChildOf(target.transform)){blocked=true;break;}
            if(blocked)continue;
            transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(delta),90);
            // Checkpoint personnel remain at their post. Investigators may approach, never
            // execute a conviction, attack or arrest from an allegation alone.
            if(!HoldsPost&&delta.magnitude>3&&Time.time>=nextActivityMove)
            {
                nextActivityMove=Time.time+2;
                var slot=routine.Current();
                var desired=target.transform.position-delta.normalized*3;
                if(slot?.Destination!=null&&navigation.TryReachable(transform.position,desired,out var reachable))slot.Destination.position=reachable;
            }
            return true;
        }
        return false;
    }

    public void Tick(NpcActivity value)
    {
        if(value==NpcActivity.Eat||value==NpcActivity.Drink)
        {
            if(actions.State.Body==BodyAction.None&&CanConsume(actions))actions.Consume(this,value==NpcActivity.Drink,2);
            return;
        }
        if(value!=NpcActivity.Work && value!=NpcActivity.Guard && value!=NpcActivity.Socialise)return;
        if(value==NpcActivity.Work&&(constructionWorking||industryWorking))
        {
            var look=constructionBuilding-transform.position;look.y=0;
            if(look.sqrMagnitude>.1f)transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(look),25);
            return;
        }
        if(value==NpcActivity.Work && workingLandmark!=null)
        {
            var look=workingLandmark.position-transform.position;look.y=0;
            if(look.sqrMagnitude>.1f)transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(look),25);
        }
        // Stationary workers stay at the chosen task point instead of abandoning their tools every few seconds.
        if(value==NpcActivity.Work)return;
        if(value==NpcActivity.Socialise&&Evening&&industry!=null&&industry.TryTaproomPoint(member.StableId,out var taproom)&&
            Vector3.Distance(transform.position,taproom)<2)return;
        if(value==NpcActivity.Guard&&Time.time<separationUntil)return;
        if(value==NpcActivity.Guard&&TryDispersePatrol())return;
        if(value==NpcActivity.Guard&&ObservePersonOfInterest())return;
        if(value==NpcActivity.Guard&&HoldsPost)
        {
            // Hold the designated post, scan rather than inadvertently wandering away from it.
            if(Time.time>=nextActivityMove)
            {
                nextActivityMove=Time.time+5+Mathf.Abs(seed%5);
                if(workingLandmark!=null)
                {
                    var look=workingLandmark.position-transform.position;look.y=0;
                    if(look.sqrMagnitude>.02f)transform.rotation=Quaternion.LookRotation(look);
                }
            }
            return;
        }
        if(Time.time<nextActivityMove)return;
        nextActivityMove=Time.time+(value==NpcActivity.Guard?2:12)+Mathf.Abs(seed%4);
        var slot=routine.Current();if(slot==null||slot.Activity!=value||slot.Destination==null)return;
        var centre=value==NpcActivity.Guard?
            ((transform.position-workBase).sqrMagnitude<(transform.position-socialBase).sqrMagnitude?socialBase:workBase):
            value==NpcActivity.Work?workBase:socialBase;
        for(int i=0;i<8;i++)
        {
            float a=(seed%360+i*137.5f+Mathf.Floor(Time.time)*37)*Mathf.Deg2Rad;
            var candidate=centre+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*(value==NpcActivity.Guard?5+i*1.5f:3+i*.35f);
            if((candidate-transform.position).sqrMagnitude<4)continue;
            if(navigation.TryReachable(transform.position,candidate,out var next))
            {slot.Destination.position=next;break;}
        }
    }
    public bool CanConsume(CharacterActions actor)=>actor==actions&&industry!=null&&industry.CanConsumePersonal(member.StableId);
    public bool TryConsume(CharacterActions actor,out Nutrition nutrition)
    {nutrition=default;return actor==actions&&industry!=null&&industry.ConsumePersonal(member.StableId,out nutrition);}
    public void End(NpcActivity value)
    {
        if(value==NpcActivity.Eat||value==NpcActivity.Drink)actions.CancelConsumption();
        if(value==NpcActivity.Sleep || value==NpcActivity.Rest)actions.Cancel();
        current=NpcActivity.Travel;
    }
    void OnDisable(){if(playerContact!=null)playerContact.CancelNpcConversation(member);playerContact=null;playerContactAnchor=null;if(motion!=null)motion.enabled=false;animationDriver.Dispose();configured=false;}
    void OnDestroy(){if(fist!=null)Destroy(fist);if(armedStrike!=null)Destroy(armedStrike);if(points!=null)Destroy(points.gameObject);animationDriver.Dispose();}
}
