using System;
using System.Collections.Generic;
using System.Linq;
using Covenant.Characters;
using Covenant.Characters.Actions;
using Covenant.Integration;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

/// <summary>Connects the existing routine, autonomy and character motor to streamed UMA inhabitants.
/// This does not create new story identities, combatants, trading inventories or quest events.</summary>
public sealed class PopulationLife : MonoBehaviour, INpcActivityExecutor, INpcActivityTick
{
    static readonly Dictionary<string,(string role,string landmark)> Cast = new()
    {
        ["CH001"] = ("ranger", "City gates"),
        ["CH002"] = ("clerk", "City archive"),
        ["CH003"] = ("dress", "Market arch"),
        ["CH004"] = ("robePlain", "Temple of the First Flame"),
        ["CH005"] = ("dressFine", "Burial grounds"),
        ["CH006"] = ("smith", "Records office"),
        ["CH007"] = ("peasant", "BurnedHouse"),
        ["CH008"] = ("guard", "Watchtower"),
        ["CH009"] = ("dress", "Refuge"),
        ["CH010"] = ("official", "Detention yard"),
        ["CH011"] = ("ranger", "Market arch"),
        ["CH012"] = ("ranger", "Mine head"),
        ["CH013"] = ("worker", "Refuge hall"),
        ["CH014"] = ("robeGreen", "Rain shrine"),
        ["CH015"] = ("dress", "Unbound Flame sanctuary"),
        ["CH016"] = ("peasant", "Signal tower"),
        ["CH017"] = ("robeFine", "Water council hall"),
        ["CH019"] = ("worker", "Signal tower"),
        ["CH020"] = ("merchant", "Refuge hall"),
        ["CH021"] = ("official", "Council archive"),
        ["CH023"] = ("worker", "Unbound Flame sanctuary"),
        ["CH024"] = ("robeFine", "Assembly hall"),
        ["CH025"] = ("official", "Well"),
        ["CH027"] = ("dress", "Common library"),
        ["CH028"] = ("robePlain", "Assembly hall"),
        ["CH029"] = ("robeMage", "Tribunal"),
        ["CH030"] = ("dressFine", "Memorial"),
        ["CH031"] = ("merchant", "Water council hall"),
        ["CH032"] = ("merchant", "Well"),
        ["CH033"] = ("merchant", "Warehouse"),
        ["CH034"] = ("robePlain", "Rain shrine"),
        ["CH035"] = ("guard", "Guard hall"),
        ["CH036"] = ("peasant", "Assembly hall"),
        ["CH037"] = ("worker", "Lighthouse"),
        ["CH038"] = ("peasant", "Border court"),
        ["CH039"] = ("robeMage", "Temple of the Twin Tides"),
        ["CH040"] = ("smith", "Arsenal"),
        ["CH041"] = ("knight", "Passage shrine"),
        ["CH042"] = ("knight", "Star Exile shrine"),
        ["CH043"] = ("robeFine", "Provincial court"),
        ["CH044"] = ("guard", "Coronation ground"),
        ["CH045"] = ("robeGreen", "Serpent Sovereign"),
        ["CH046"] = ("robePlain", "Sacred archive"),
        ["CH047"] = ("dressFine", "Celestial observatory"),
        ["CH048"] = ("official", "Assembly hall"),
    };
    PopulationMember member;
    PopulationNavigation navigation;
    PopulationClock clock;
    Vector3 home;
    string role, landmark;
    Transform points;
    CharacterMotion motion;
    CharacterActions actions;
    NpcRoutine routine;
    NpcAutonomy autonomy;
    Animator animator;
    RuntimeAnimatorController controller;
    PlayableGraph graph;
    AnimationMixerPlayable mixer;
    AnimationClipPlayable idle, walk, activity;
    AnimationClip activityClip;
    AnimationClip[] clips;
    int revision = -1, seed;
    float retry, speed, lastPositionTime;
    Vector3 previousPosition;
    NpcActivity current = NpcActivity.Idle;
    bool configured, warned;
    float nextActivityMove;
    Transform workingLandmark;
    Vector3 workBase, socialBase;
    public bool HasLocomotion => graph.IsValid();
    public bool HasRoutine => configured;
    public string Activity => current.ToString();

    public void Initialize(PopulationMember person, PopulationNavigation nav, PopulationClock time)
    {
        member=person; navigation=nav; clock=time; home=transform.position;
        unchecked { seed=17; foreach(char ch in member.name) seed=seed*31+ch; }
        if (!string.IsNullOrEmpty(member.Role)) { role=member.Role; landmark=member.Landmark; }
        else if (!string.IsNullOrEmpty(member.Id) && Cast.TryGetValue(member.Id,out var cast)) { role=cast.role; landmark=cast.landmark; }
        else
        {
            // Legacy scene contains no occupation field. Use settlement context until a repopulate persists the exact outfit role.
            string group=member.transform.parent.name.ToLowerInvariant();
            role=member.name.StartsWith("Bandit")?"bandit":group.Contains("mining")?"miner":
                group.Contains("ember") || group.Contains("forge")?"smith":
                group.Contains("harbour") || group.Contains("fishing")?"worker":
                group.Contains("capital") || group.Contains("court")?"guard":
                group.Contains("market") || group.Contains("crossroads")?"merchant":"peasant";
            if ((seed & 3) >= 2 && role != "bandit") role="peasant";
        }
    }

    void OnEnable()
    {
        if (member == null) return;
        retry=Time.time; previousPosition=transform.position;
        lastPositionTime=Time.time;
    }

    void Update()
    {
        if (navigation == null || clock == null || !navigation.Ready) return;
        if (!EnsureAnimation()) return;
        if (Time.time >= retry && (!configured || revision != navigation.Revision))
        {
            retry=Time.time+1.5f;
            ConfigureRoutine();
        }
        if (motion != null)
        {
            var velocity=motion.Velocity; velocity.y=0;
            speed=Mathf.Lerp(speed,velocity.magnitude,1-Mathf.Exp(-Time.deltaTime*9));
            float moving=Mathf.Clamp01(speed/.7f);
            float task=activityClip!=null && activity.IsValid() ? 1-moving : 0;
            mixer.SetInputWeight(0,1-moving-task);
            mixer.SetInputWeight(1,moving);
            mixer.SetInputWeight(2,task);
            Loop(idle);Loop(walk);if(activity.IsValid())Loop(activity);
            if (moving>.05f)
            {
                float authored=walk.GetAnimationClip().averageSpeed.magnitude;
                walk.SetSpeed(Mathf.Clamp(speed/(authored>.15f?authored:2f),.55f,1.5f));
            }
            // A blocked route is re-planned against the same authored anchors, never teleported.
            if(Time.time-lastPositionTime>5f)
            {
                if(configured && speed<.03f && current==NpcActivity.Travel && (transform.position-previousPosition).sqrMagnitude<.03f)
                    configured=false;
                lastPositionTime=Time.time; previousPosition=transform.position;
            }
        }
    }

    bool EnsureAnimation()
    {
        var candidate=GetComponentInChildren<Animator>();
        if(candidate==null || candidate.avatar==null || !candidate.avatar.isValid || candidate.runtimeAnimatorController==null)
            return false; // wait for asynchronous UMA population build
        if(graph.IsValid() && candidate==animator && candidate.runtimeAnimatorController==controller) return true;
        StopGraph();
        animator=candidate; controller=candidate.runtimeAnimatorController;
        clips=controller.animationClips.Distinct().ToArray();
        var idleClip=FindClip("idle","stand");
        var walkClip=FindClip("walk");
        if(idleClip==null || walkClip==null)
        {
            if(!warned){Debug.LogWarning("Population animation requires idle and walk clips: "+name,this);warned=true;}
            if(motion!=null) motion.enabled=false;
            return false;
        }
        animator.applyRootMotion=false;
        graph=PlayableGraph.Create("Population locomotion: "+name);
        graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
        mixer=AnimationMixerPlayable.Create(graph,3);
        idle=AnimationClipPlayable.Create(graph,idleClip);
        walk=AnimationClipPlayable.Create(graph,walkClip);
        idle.SetApplyFootIK(true); walk.SetApplyFootIK(true);
        graph.Connect(idle,0,mixer,0); graph.Connect(walk,0,mixer,1);
        mixer.SetInputWeight(0,1);
        var output=AnimationPlayableOutput.Create(graph,"UMA movement",animator);
        output.SetSourcePlayable(mixer);
        idle.SetTime(Mathf.Abs(seed%100)/100f*idleClip.length);
        graph.Play();
        if(motion!=null) motion.enabled=configured;
        if(configured) SetActivityClip(current);
        return true;
    }

    static void Loop(AnimationClipPlayable playable)
    {
        if(!playable.IsValid())return;
        var clip=playable.GetAnimationClip();
        if(clip!=null && clip.length>0 && playable.GetTime()>=clip.length)playable.SetTime(playable.GetTime()%clip.length);
    }

    AnimationClip FindClip(params string[] words)
    {
        if(clips==null)return null;
        foreach(string word in words)
        {
            var match=clips.FirstOrDefault(c => c != null && c.name.IndexOf(word,StringComparison.OrdinalIgnoreCase)>=0
                && c.name.IndexOf("back",StringComparison.OrdinalIgnoreCase)<0 && c.name.IndexOf("turn",StringComparison.OrdinalIgnoreCase)<0 && c.name.IndexOf("strafe",StringComparison.OrdinalIgnoreCase)<0);
            if(match!=null)return match;
        }
        return null;
    }

    Transform Settlement()
    {
        if(navigation.World==null)return null;
        if(!string.IsNullOrEmpty(member.SettlementPath))
        {
            var authored=navigation.World.Find(member.SettlementPath);
            if(authored!=null)return authored;
        }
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
        var exact=Landmark(settlement,landmark);
        if(exact!=null)return exact;
        return role switch
        {
            "smith"=>Landmark(settlement,"forge","smith","arsenal"),
            "miner"=>Landmark(settlement,"mine","smelter"),
            "merchant"=>Landmark(settlement,"market","warehouse","stall"),
            "guard" or "knight" or "ranger"=>Landmark(settlement,"gate","watchtower","guard"),
            "worker"=>Landmark(settlement,"mill","dock","pier","warehouse","farm"),
            "official" or "clerk"=>Landmark(settlement,"archive","hall","court"),
            _=>Landmark(settlement,"well","market","square","hall")
        };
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
        workingLandmark=workAnchor;
        var publicAnchor=Landmark(settlement,"market","well","square","hall","gate");
        if(!Point(workAnchor,1,9,out var work) && !Point(null,1,9,out work))return;
        if(!Point(publicAnchor,2,15,out var social) && !Point(null,2,15,out social))social=work;
        if(!navigation.TryReachable(transform.position,home,out var rest))rest=work;
        if(points==null){points=new GameObject(name+" routine anchors").transform;points.SetParent(navigation.transform,false);}
        workBase=work;socialBase=social;
        var workPoint=Anchor("Work",work);
        var socialPoint=Anchor("Public",social);
        var restPoint=Anchor("Home",rest);
        bool guard=role=="guard"||role=="knight"||role=="ranger"||role=="bandit";
        float offset=Mathf.Abs(seed%25)*.025f;
        RoutineSlot Slot(float hour,NpcActivity action,Transform destination)=>new(){StartHour=hour+offset,Activity=action,Destination=destination};
        var slots=guard?new[]{Slot(0,NpcActivity.Guard,workPoint),Slot(4,NpcActivity.Guard,socialPoint),Slot(7,NpcActivity.Guard,workPoint),
            Slot(9,NpcActivity.Guard,socialPoint),Slot(12,NpcActivity.Guard,workPoint),Slot(15,NpcActivity.Guard,socialPoint),Slot(19,NpcActivity.Guard,workPoint),Slot(22,NpcActivity.Guard,socialPoint)}
            :new[]{Slot(0,NpcActivity.Sleep,restPoint),Slot(6,NpcActivity.Travel,socialPoint),Slot(7,NpcActivity.Work,workPoint),
            Slot(10,NpcActivity.Socialise,socialPoint),Slot(11,NpcActivity.Work,workPoint),Slot(13,NpcActivity.Rest,socialPoint),
            Slot(14,NpcActivity.Work,workPoint),Slot(18,NpcActivity.Socialise,socialPoint),Slot(21,NpcActivity.Sleep,restPoint)};
        if(motion==null)
        {
            var motor=GetComponent<CharacterController>()??gameObject.AddComponent<CharacterController>();
            motor.height=1.8f;motor.radius=.30f;motor.center=new Vector3(0,.9f,0);motor.stepOffset=.32f;motor.slopeLimit=45;
            actions=GetComponent<CharacterActions>()??gameObject.AddComponent<CharacterActions>();
            routine=GetComponent<NpcRoutine>()??gameObject.AddComponent<NpcRoutine>();
            autonomy=GetComponent<NpcAutonomy>()??gameObject.AddComponent<NpcAutonomy>();
            motion=GetComponent<CharacterMotion>()??gameObject.AddComponent<CharacterMotion>();
            motion.SetSource(autonomy);
        }
        routine.Configure(clock,slots);autonomy.Configure(routine,actions,this);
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
        nextActivityMove=Time.time+8+Mathf.Abs(seed%9);
        if(value==NpcActivity.Rest || value==NpcActivity.Sleep)actions.Rest(value==NpcActivity.Sleep);
        SetActivityClip(value);
    }
    public void Tick(NpcActivity value)
    {
        if(value!=NpcActivity.Work && value!=NpcActivity.Guard && value!=NpcActivity.Socialise)return;
        if(value==NpcActivity.Work && workingLandmark!=null)
        {
            var look=workingLandmark.position-transform.position;look.y=0;
            if(look.sqrMagnitude>.1f)transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(look),25);
        }
        if(Time.time<nextActivityMove)return;
        nextActivityMove=Time.time+12+Mathf.Abs(seed%13);
        var slot=routine.Current();if(slot==null||slot.Activity!=value||slot.Destination==null)return;
        var centre=value==NpcActivity.Guard?
            ((transform.position-workBase).sqrMagnitude<(transform.position-socialBase).sqrMagnitude?socialBase:workBase):
            value==NpcActivity.Work?workBase:socialBase;
        for(int i=0;i<8;i++)
        {
            float a=(seed%360+i*137.5f+Mathf.Floor(Time.time)*37)*Mathf.Deg2Rad;
            var candidate=centre+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*(value==NpcActivity.Guard?2:3+i*.35f);
            if((candidate-transform.position).sqrMagnitude<4)continue;
            if(navigation.TryReachable(transform.position,candidate,out var next))
            {slot.Destination.position=next;break;}
        }
    }
    public void End(NpcActivity value)
    {
        if(value==NpcActivity.Sleep || value==NpcActivity.Rest)actions.Cancel();
        current=NpcActivity.Travel;
        SetActivityClip(current);
    }
    void SetActivityClip(NpcActivity value)
    {
        if(!graph.IsValid())return;
        var clip=value switch
        {
            NpcActivity.Work when role=="smith"=>FindClip("hammer","smith","forge"),
            NpcActivity.Work when role=="miner"=>FindClip("mine","pickaxe","dig"),
            NpcActivity.Work=>FindClip("work","carry"),
            NpcActivity.Socialise=>FindClip("talk","conversation","gesture"),
            NpcActivity.Rest=>FindClip("sit","rest"),
            NpcActivity.Sleep=>FindClip("sleep","lie"),
            _=>null
        };
        if(clip==activityClip)return;
        if(activity.IsValid()){mixer.DisconnectInput(2);graph.DestroyPlayable(activity);}
        activityClip=clip;
        if(clip!=null){activity=AnimationClipPlayable.Create(graph,clip);graph.Connect(activity,0,mixer,2);}
        else mixer.SetInputWeight(2,0);
    }

    void StopGraph()
    {
        if(graph.IsValid())graph.Destroy();
        activityClip=null;
    }
    void OnDisable(){if(motion!=null)motion.enabled=false;StopGraph();configured=false;}
    void OnDestroy(){if(points!=null)Destroy(points.gameObject);}
}
