using System;
using System.Linq;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using UnityEngine;
using Covenant.Dialogue;
using Covenant.Integration;
using Covenant.Characters.Actions;
using Covenant.WorldMemory;

public sealed class PopulationConversations : MonoBehaviour
{
    PopulationStreamer world;
    NpcWorldHost host;
    PopulationMember[] residents;
    readonly Dictionary<string,double> next=new();
    readonly HashSet<string> busy=new();
    readonly Dictionary<string,string> speech=new();
    readonly Dictionary<string,Guid> speechOwners=new();
    int activeConversations;
    CancellationTokenSource lifetime;
    static readonly HttpClient http=new HttpClient{Timeout=TimeSpan.FromSeconds(20)};
    double nextScan;
    public void Configure(PopulationStreamer owner,NpcWorldHost mind,PopulationMember[] people)
    {world=owner;host=mind;residents=people;lifetime=new CancellationTokenSource();}
    double Now=>QuestWorldClock.SimulationTimestamp.ToUnixTimeSeconds();
    public bool Busy(string id)=>busy.Contains(id);
    public string Speech(string id)=>speech.TryGetValue(id,out var value)?value:"";
    bool Available(PopulationMember m)=>m!=null&&m.isActiveAndEnabled&&m.GetComponent<CharacterActions>()?.Condition.Conscious==true;
    bool Social(PopulationMember m)=>m.GetComponent<PopulationLife>()?.Activity=="Socialise";
    bool Reach(PopulationMember a,PopulationMember b)
    {
        if(!Available(a)||!Available(b)||Vector3.Distance(a.transform.position,b.transform.position)>2.5f)return false;
        var start=a.transform.position+Vector3.up;var delta=b.transform.position+Vector3.up-start;
        foreach(var hit in Physics.RaycastAll(start,delta.normalized,delta.magnitude,~0,QueryTriggerInteraction.Ignore))
            if(!hit.transform.IsChildOf(a.transform)&&!hit.transform.IsChildOf(b.transform))return false;
        return true;
    }
    void Update()
    {
        if(world==null||lifetime==null||Now<nextScan||activeConversations>=3)return;
        if(string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("COVENANT_DIALOGUE_ENDPOINT"))||string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("COVENANT_DIALOGUE_MODEL")))return;
        var mode=Covenant.Core.GameLifecycle.Instance;
        if(mode==null||!mode.Modes.AcceptsMovement)return;
        nextScan=Now+30;
        var active=residents.Where(Available).ToArray();
        foreach(var a in active)
        {
            var id=a.Sheet.StableId;
            if(Busy(id)||!Social(a)||(next.TryGetValue(id,out var until)&&Now<until))continue;
            var b=active.Where(x=>x!=a&&!Busy(x.Sheet.StableId)&&Social(x)&&Reach(a,x)).OrderBy(x=>(x.transform.position-a.transform.position).sqrMagnitude).FirstOrDefault();
            if(b==null)continue;
            next[id]=Now+600;next[b.Sheet.StableId]=Now+600;
            Converse(a,b);
            if(activeConversations>=3)break;
        }
    }
    async void Converse(PopulationMember a,PopulationMember b)
    {
        var x=a.GetComponent<NpcIdentity>();var y=b.GetComponent<NpcIdentity>();
        if(x==null||y==null)return;
        var ax=a.GetComponent<CharacterActions>();var ay=b.GetComponent<CharacterActions>();
        if(!ax.State.TrySpeech(SpeechAction.Speaking))return;
        if(!ay.State.TrySpeech(SpeechAction.Listening)){ax.State.TrySpeech(SpeechAction.Silent);return;}
        busy.Add(x.Id);busy.Add(y.Id);activeConversations++;
        var conversationId=Guid.NewGuid();
        try
        {
            var endpoint=Environment.GetEnvironmentVariable("COVENANT_DIALOGUE_ENDPOINT");
            var model=Environment.GetEnvironmentVariable("COVENANT_DIALOGUE_MODEL");
            if(string.IsNullOrWhiteSpace(endpoint)||string.IsNullOrWhiteSpace(model))return;
            var engine=new DialogueEngine(host.World.Memory,new LocalLanguageModel(http,new Uri(endpoint),model));
            var session=new ConversationSession();string input=null;
            var spoken=new HashSet<string>();
            var crowd=residents.Where(m=>m!=a&&m!=b&&Available(m)&&Social(m)&&Reach(a,m)).Take(4).ToArray();
            var participants=new[]{a,b}.Concat(crowd).ToArray();
            for(int turn=0;turn<12;turn++)
            {
                if(!Reach(a,b)||!Social(a)||!Social(b))break;
                var current=participants[turn%participants.Length];var previous=participants[(turn+participants.Length-1)%participants.Length];
                if(!Available(current)||!Social(current)||(current!=a&&!Reach(a,current)))continue;
                var speaker=current.GetComponent<NpcIdentity>();var listener=previous.GetComponent<NpcIdentity>();if(speaker==null||listener==null)continue;
                var decision=world.Conversations.Assess(speaker,listener.Id,Now,false,turn/2,turn<2,host.World);
                if(decision!=ConversationMind.Decision.Continue)continue;
                world.Conversations.Reinforce(speaker.Id,listener.Id,host.World);
                var request=new DialogueRequest(speaker.Id,listener.Id,speaker.Occupation,
                    new EnvironmentContext(speaker.HomeSettlement,"","","","Socialise"),speaker.Personality,speaker.Emotion,
                    host.World.RelationshipsOf(speaker.Id),Intent.SmallTalk,input,Array.Empty<QuestContext>(),new[]{listener.Id,speaker.HomeSettlement});
                var response=await engine.SpeakAsync(request,session,lifetime.Token);
                if(lifetime.IsCancellationRequested||!Reach(a,b)||!Available(current)||!Social(current))break;
                if(response.Silence){world.Conversations.Refused(speaker.Id,listener.Id,Now);break;}
                spoken.Add(speaker.Id);speech[speaker.Id]=response.Text;speechOwners[speaker.Id]=conversationId;input=response.Text;
                if(response.PositiveWeight.HasValue&&response.NegativeWeight.HasValue&&response.PositiveWeight.Value>0&&response.NegativeWeight.Value>0&&Mathf.Abs(response.PositiveWeight.Value-response.NegativeWeight.Value)<=.1f&&speaker.Personality.Aggression<.65f){world.Conversations.ResolveDisagreement(host.World,speaker,listener.Id,Now,response.PositiveWeight.Value,response.NegativeWeight.Value);break;}
            }
        }
        catch(OperationCanceledException){}
        catch(Exception e){Debug.LogWarning("Resident conversation: "+e.Message);}
        finally
        {
            busy.Remove(x.Id);busy.Remove(y.Id);activeConversations--;
            foreach(var id in speechOwners.Where(kv=>kv.Value==conversationId).Select(kv=>kv.Key).ToArray()){speechOwners.Remove(id);speech.Remove(id);}
            if(ax!=null)ax.State.TrySpeech(SpeechAction.Silent);
            if(ay!=null)ay.State.TrySpeech(SpeechAction.Silent);
        }
    }
    void OnDestroy(){lifetime?.Cancel();}
}
