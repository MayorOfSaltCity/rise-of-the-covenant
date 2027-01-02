using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

public enum PopulationMotionTask { None, Observe, Speak, Listen, Hold, Gather, GroundRepair, Mining, Plowing, Fishing }

/// <summary>Humanoid-only playables; the CharacterMotion motor, never a clip, owns displacement.</summary>
public sealed class PopulationAnimationDriver
{
    Animator animator;
    Avatar avatar;
    PopulationAnimationLibrary library;
    PopulationAnimationLibrary.ClipSet set;
    PlayableGraph graph;
    AnimationMixerPlayable mixer;
    AnimationClipPlayable idle, walk, activity, run;
    PopulationMotionTask active;
    AnimationClip phaseLoop, phaseStop;
    bool stopping;
    float nextSpeech, taskWeight, moveWeight;
    GameObject prop;
    int seed, avatarRevision;
    bool walkIk,runIk;
    public bool Ready=>graph.IsValid();

    public bool Ensure(Animator candidate,PopulationAnimationLibrary source,PopulationCharacterSheet sheet,int variationSeed,int revision)
    {
        // Regional quality changes must not leave a presented body frozen.
        if(candidate!=null)
        {
            if(!candidate.enabled)candidate.enabled=true;
            if(candidate.cullingMode!=AnimatorCullingMode.AlwaysAnimate)candidate.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            if(candidate.updateMode!=AnimatorUpdateMode.Normal)candidate.updateMode=AnimatorUpdateMode.Normal;
        }
        if(graph.IsValid()&&candidate!=null&&animator==candidate&&avatar==candidate.avatar&&library==source&&avatarRevision==revision)return true;
        if(candidate==null||candidate.avatar==null||!candidate.avatar.isValid||!candidate.avatar.isHuman||
           source==null||source.For(sheet)==null||!source.For(sheet).Valid){Dispose();return false;}
        if(graph.IsValid()&&animator==candidate&&avatar==candidate.avatar&&library==source&&avatarRevision==revision)return true;
        Dispose(); animator=candidate;avatar=candidate.avatar;library=source;set=source.For(sheet);seed=variationSeed;avatarRevision=revision;
        animator.applyRootMotion=false;
        var neutral=(seed&1)==1&&set.idleAlt!=null?set.idleAlt:set.idle;
        graph=PlayableGraph.Create("Population animation "+sheet.StableId);
        // Unity evaluates the pose every game frame, independently of AI/routine
        // update frequency. Tick only supplies locomotion/task blend parameters.
        graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
        mixer=AnimationMixerPlayable.Create(graph,4);
        idle=Connect(neutral,0);walk=Connect(set.walk,1);run=Connect(set.run!=null?set.run:set.walk,3);
        idle.SetApplyFootIK(true);walk.SetApplyFootIK(false);run.SetApplyFootIK(false);walkIk=runIk=false;
        mixer.SetInputWeight(0,1);
        var output=AnimationPlayableOutput.Create(graph,"UMA body",animator);
        output.SetSourcePlayable(mixer);
        idle.SetTime((uint)seed%97/97.0*neutral.length);
        graph.Play();return true;
    }

    AnimationClipPlayable Connect(AnimationClip clip,int port)
    {
        var playable=AnimationClipPlayable.Create(graph,clip);graph.Connect(playable,0,mixer,port);return playable;
    }
    static void Wrap(AnimationClipPlayable playable)
    {
        if(!playable.IsValid())return;
        var clip=playable.GetAnimationClip();
        if(clip!=null&&clip.length>0&&playable.GetTime()>=clip.length)
            playable.SetTime(playable.GetTime()%clip.length);
    }

    public void Tick(float horizontalSpeed,PopulationMotionTask requested,float delta)
    {
        if(!Ready)return;
        float move=Mathf.Clamp01(horizontalSpeed/.7f);
        moveWeight=Mathf.MoveTowards(moveWeight,move,delta*7);
        float runWeight=Mathf.InverseLerp(2.1f,4f,horizontalSpeed);
        walk.SetSpeed(Mathf.Clamp(horizontalSpeed/2f,.2f,1.5f));
        run.SetSpeed(Mathf.Clamp(horizontalSpeed/4f,.2f,1.5f));
        // Moving/interrupting a task cancels its prop and pose immediately. Stationary departures get a stop phase.
        if(horizontalSpeed>.12f){if(active!=PopulationMotionTask.None||activity.IsValid())ClearTask();}
        else
        {
            if(requested!=active)
            {
                if(!stopping&&requested==PopulationMotionTask.None&&active!=PopulationMotionTask.None&&phaseStop!=null)
                {SetPhase(phaseStop);phaseLoop=null;stopping=true;active=PopulationMotionTask.None;}
                else if(!stopping||requested!=PopulationMotionTask.None)Start(requested);
            }
            else if(!activity.IsValid() && (requested==PopulationMotionTask.Speak||requested==PopulationMotionTask.Listen) && Time.time>=nextSpeech)
                Start(requested);
            if(activity.IsValid()&&activity.GetTime()>=activity.GetAnimationClip().length)
            {
                if(stopping){ClearTask();}
                else if(phaseLoop!=null)
                {
                    if(activity.GetAnimationClip()==phaseLoop)Wrap(activity);
                    else SetPhase(phaseLoop);
                }
                else {RemovePhase();RemoveProp();nextSpeech=Time.time+3+(uint)seed%4;}
            }
        }
        float desired=activity.IsValid()&&horizontalSpeed<=.12f?1:0;
        taskWeight=Mathf.MoveTowards(taskWeight,desired,delta*6);
        float task=activity.IsValid()?(1-moveWeight)*taskWeight:0;
        mixer.SetInputWeight(0,Mathf.Max(0,1-moveWeight-task));
        float walking=moveWeight*(1-runWeight),running=moveWeight*runWeight;
        bool useWalkIk=walking>.001f,useRunIk=running>.001f;
        if(walkIk!=useWalkIk){walk.SetApplyFootIK(useWalkIk);walkIk=useWalkIk;}
        if(runIk!=useRunIk){run.SetApplyFootIK(useRunIk);runIk=useRunIk;}
        mixer.SetInputWeight(1,walking);mixer.SetInputWeight(2,task);mixer.SetInputWeight(3,running);
        Wrap(idle);Wrap(walk);Wrap(run);
    }

    void Start(PopulationMotionTask task)
    {
        ClearTask();active=task;
        AnimationClip first=null,loop=null,stop=null;GameObject tool=null;
        switch(task)
        {
            case PopulationMotionTask.Observe:loop=(seed&1)==0?library.look:library.lookAlt;break;
            case PopulationMotionTask.Speak:if(Time.time>=nextSpeech)first=set.talk;break;
            case PopulationMotionTask.Listen:if(Time.time>=nextSpeech)first=library.nod;break;
            case PopulationMotionTask.Hold:loop=library.hold;break;
            case PopulationMotionTask.Gather:loop=(seed&1)==0?set.gather:set.gatherAlt;break;
            case PopulationMotionTask.GroundRepair:first=set.hammerStart;loop=set.hammerLoop;stop=set.hammerStop;tool=library.hammer;break;
            case PopulationMotionTask.Mining:loop=set.mine;tool=library.pickaxe;break;
            case PopulationMotionTask.Plowing:first=set.plowStart;loop=set.plowLoop;stop=set.plowStop;tool=library.plow;break;
            case PopulationMotionTask.Fishing:first=set.fishStart;loop=set.fishLoop;stop=set.fishStop;tool=library.rod;break;
        }
        // Don't mime tool work if the required model or hand attachment is unavailable.
        bool requiresTool=task==PopulationMotionTask.GroundRepair||task==PopulationMotionTask.Mining||
            task==PopulationMotionTask.Plowing||task==PopulationMotionTask.Fishing;
        if(requiresTool&&!Attach(tool)){active=task;return;}
        phaseLoop=loop;phaseStop=stop;
        if(first!=null||loop!=null)SetPhase(first!=null?first:loop);
    }
    bool Attach(GameObject model)
    {
        if(model==null||animator==null)return false;
        var hand=animator.GetBoneTransform(HumanBodyBones.RightHand);
        if(hand==null)return false;
        prop=Object.Instantiate(model,hand,false);
        prop.transform.localPosition=Vector3.zero;prop.transform.localRotation=Quaternion.identity;
        // The vendor grip pivot is the default; individual UMA grips require visual tuning.
        foreach(var collider in prop.GetComponentsInChildren<Collider>())collider.enabled=false;
        return true;
    }
    void SetPhase(AnimationClip clip){RemovePhase();if(clip!=null&&clip.humanMotion)activity=Connect(clip,2);}
    void RemovePhase(){if(activity.IsValid()){mixer.DisconnectInput(2);graph.DestroyPlayable(activity);activity=default;}}
    void RemoveProp(){if(prop!=null){prop.SetActive(false);Object.Destroy(prop);prop=null;}}
    void ClearTask(){RemovePhase();RemoveProp();active=PopulationMotionTask.None;phaseLoop=null;phaseStop=null;stopping=false;taskWeight=0;}
    public void Dispose()
    {
        RemoveProp();if(graph.IsValid())graph.Destroy();
        graph=default;activity=default;active=PopulationMotionTask.None;phaseLoop=null;phaseStop=null;
        stopping=false;taskWeight=0;moveWeight=0;animator=null;avatar=null;
    }
}
