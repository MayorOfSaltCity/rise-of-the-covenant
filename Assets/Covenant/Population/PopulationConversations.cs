using System;
using System.Linq;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Text;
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
    CancellationTokenSource lifetime, background;
    Task warmup;
    float nextModelRefresh,nextPlayerLookup;
    readonly List<PopulationMember> activeSocial=new();
    [Serializable] sealed class WarmupRequest { public string model; public bool stream=false; public int keep_alive=-1; }
    static readonly HttpClient http=new HttpClient{Timeout=TimeSpan.FromSeconds(60)};
    double nextScan,nextPlayerScan,approachUntil;
    float nextApproachPath;
    IrenInteraction player;
    PopulationMember approaching;
    public void Configure(PopulationStreamer owner,NpcWorldHost mind,PopulationMember[] people)
    {
        world=owner;host=mind;residents=people;lifetime=new CancellationTokenSource();
        warmup=WarmLocalModel(lifetime.Token);
        nextModelRefresh=Time.realtimeSinceStartup+120;
    }
    async Task WarmLocalModel(CancellationToken ct)
    {
        try
        {
            var settings=PopulationDialogueSettings.Read();
            // Only the configured local Ollama port supports this native preload endpoint.
            // An empty request loads weights only, not dialogue or invented world memories.
            if(settings.endpoint.Port!=11434)return;
            var uri=new UriBuilder(settings.endpoint){Path="/api/generate",Query="",Fragment=""}.Uri;
            using var limit=CancellationTokenSource.CreateLinkedTokenSource(ct);
            limit.CancelAfter(TimeSpan.FromSeconds(25));
            string body=JsonUtility.ToJson(new WarmupRequest{model=settings.model});
            using var content=new StringContent(body,Encoding.UTF8,"application/json");
            using var response=await http.PostAsync(uri,content,limit.Token);
            response.EnsureSuccessStatusCode();
            Debug.Log("COVENANT_DIALOGUE_MODEL_READY "+settings.model);
        }
        catch(OperationCanceledException) when(ct.IsCancellationRequested){}
        catch(Exception ex)
        {
            nextScan=Math.Max(nextScan,Now+900);
            Debug.LogWarning("Local dialogue model warmup: "+ex.Message);
        }
    }
    public void PauseForPlayer(){background?.Cancel();}
    public async Task WaitForPlayerInference(CancellationToken ct)
    {
        PauseForPlayer();
        // Await at most the caller's deadline, rather than queueing behind a background conversation.
        while(activeConversations>0||(warmup!=null&&!warmup.IsCompleted))await Task.Delay(50,ct);
        ct.ThrowIfCancellationRequested();
    }
    double Now=>QuestWorldClock.SimulationTimestamp.ToUnixTimeSeconds();
    public bool Busy(string id)=>busy.Contains(id);
    bool PlayerSocial(PopulationMember m)
    {
        if(!Available(m)||m.Sheet==null||world.FreeWill==null||world.FreeWill.Get(m.StableId)?.Action==FreeWillController.Intent.Fight)return false;
        var life=m.GetComponent<PopulationLife>();
        return life!=null&&!life.HasShelterRoute&&!life.IndustryWorking&&(Social(m)||world.FreeWill.Get(m.StableId)?.Action==FreeWillController.Intent.Socialise);
    }
    void CancelApproach()
    {
        if(approaching!=null)
        {
            // Acceptance transfers ownership to the dialogue panel. Cancelling the old
            // approach here would clear the confirmed conversation's locomotion hold.
            if(player!=null&&player.IsConversingWith(approaching)){approaching=null;return;}
            player?.CancelNpcConversation(approaching);
            approaching.GetComponent<PopulationLife>()?.EndPlayerConversation(player);
        }
        approaching=null;
    }
    void UpdatePlayerEncounter()
    {
        if(player==null&&Time.unscaledTime>=nextPlayerLookup){nextPlayerLookup=Time.unscaledTime+1;player=FindFirstObjectByType<IrenInteraction>();}
        if(player==null){CancelApproach();return;}
        if(approaching!=null)
        {
            if(player.IsConversingWith(approaching)){approaching=null;return;}
            if(!Available(approaching)||world.FreeWill.Get(approaching.StableId)?.Action==FreeWillController.Intent.Fight||
                approaching.GetComponent<PopulationLife>()?.HasShelterRoute==true||!player.HasIncoming(approaching)||Time.unscaledTime>=approachUntil||
                Vector3.Distance(player.transform.position,approaching.transform.position)>12)
            {CancelApproach();return;}
            // Only the resident who requested the encounter may open its dialogue panel.
            if(player.ReceiveNpcConversation(approaching)){approaching=null;return;}
            if(Time.time>=nextApproachPath)
            {
                nextApproachPath=Time.time+1;
                if(!approaching.GetComponent<PopulationLife>().TryApproachPlayer(player))CancelApproach();
            }
            return;
        }
        if(!player.CanReceiveNpcConversation||Now<nextPlayerScan)return;
        nextPlayerScan=Now+60;
        var candidate=residents.Where(m=>PlayerSocial(m)&&!Busy(m.StableId)&&world.Conversations.CanInitiate(m.StableId,"CH001",Now)
                    &&(m.transform.position-player.transform.position).sqrMagnitude<64f)
            .Select(m=>new {m,npc=m.GetComponent<NpcIdentity>()}).Where(x=>x.npc!=null&&ConversationDrive.Desire(x.npc.Personality,x.npc.Emotion,1)>.16f)
            .OrderBy(x=>(x.m.transform.position-player.transform.position).sqrMagnitude)
            .ThenBy(x=>x.m.StableId,StringComparer.Ordinal).Select(x=>x.m).FirstOrDefault();
        if(candidate==null||!player.ReserveNpcConversation(candidate))return;
        world.Conversations.MarkEncounter(candidate.StableId,"CH001",Now);
        if(player.ReceiveNpcConversation(candidate))return;
        if(!candidate.GetComponent<PopulationLife>().TryApproachPlayer(player))
        {player.CancelNpcConversation(candidate);return;}
        approaching=candidate;approachUntil=Time.unscaledTime+45f;nextApproachPath=Time.time+1;
    }
    public string Speech(string id)=>speech.TryGetValue(id,out var value)?value:"";
    bool Available(PopulationMember m)=>m!=null&&m.IsPresented&&m.isActiveAndEnabled&&m.GetComponent<CharacterActions>()?.Condition.Conscious==true;
    bool Social(PopulationMember m)=>m.GetComponent<PopulationLife>()?.Activity=="Socialise";
    bool Reach(PopulationMember a,PopulationMember b)
    {
        if(!Available(a)||!Available(b)||(a.transform.position-b.transform.position).sqrMagnitude>6.25f)return false;
        var start=a.transform.position+Vector3.up;var delta=b.transform.position+Vector3.up-start;
        foreach(var hit in Physics.RaycastAll(start,delta.normalized,delta.magnitude,~0,QueryTriggerInteraction.Ignore))
            if(!hit.transform.IsChildOf(a.transform)&&!hit.transform.IsChildOf(b.transform))return false;
        return true;
    }
    void Update()
    {
        if(world==null||lifetime==null)return;
        var mode=Covenant.Core.GameLifecycle.Instance;
        if(mode==null||!mode.Modes.AcceptsMovement){CancelApproach();return;}
        if(Time.realtimeSinceStartup>=nextModelRefresh&&activeConversations==0&&player?.PanelOpen!=true&&(warmup==null||warmup.IsCompleted))
        {
            nextModelRefresh=Time.realtimeSinceStartup+120;
            warmup=WarmLocalModel(lifetime.Token);
        }
        UpdatePlayerEncounter();
        // Do not queue new background inference while the player is speaking.
        if(approaching!=null||player?.PanelOpen==true||Now<nextScan||activeConversations>=1||(warmup!=null&&!warmup.IsCompleted))return;
        nextScan=Now+30;
        activeSocial.Clear();
        foreach(var resident in residents)if(Available(resident)&&Social(resident)&&!Busy(resident.StableId))activeSocial.Add(resident);
        foreach(var a in activeSocial)
        {
            var id=a.Sheet.StableId;
            if(Busy(id)||!Social(a)||(next.TryGetValue(id,out var until)&&Now<until))continue;
            PopulationMember b=null;
            float best=6.25f;
            foreach(var candidate in activeSocial)
            {
                if(candidate==a||Busy(candidate.StableId))continue;
                float distance=(candidate.transform.position-a.transform.position).sqrMagnitude;
                if(distance>best||(b!=null&&distance>=best)||!Reach(a,candidate))continue;
                b=candidate;best=distance;
            }
            if(b==null)continue;
            next[id]=Now+600;next[b.Sheet.StableId]=Now+600;
            Converse(a,b);
            if(activeConversations>=1)break;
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
        var ambient=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
        background=ambient;
        var conversationId=Guid.NewGuid();
        try
        {
            var settings=PopulationDialogueSettings.Read();
            var engine=new DialogueEngine(host.World.Memory,new LocalLanguageModel(http,settings.endpoint,settings.model,
                tokenBudget:()=>Covenant.Performance.PerformancePolicy.InferenceTokens(Covenant.Performance.MobilePerformance.RenderTier),cooldownMilliseconds:400));
            var session=new ConversationSession();string input=null;
            var spoken=new HashSet<string>();
            var episodes=new Dictionary<(string,string),Guid>();
            void Heard(NpcIdentity observer,NpcIdentity other,string speaker,string text)
            {
                var pair=(observer.Id,other.Id);
                if(!episodes.TryGetValue(pair,out var id)){id=Guid.NewGuid();episodes.Add(pair,id);}
                world.Conversations.RecordDialogueTurn(host.World,id,observer.Id,other.Id,observer.HomeSettlement,Now,speaker,text);
            }
            var crowd=residents.Where(m=>m!=a&&m!=b&&Available(m)&&Social(m)&&Reach(a,m)).Take(4).ToArray();
            var participants=new[]{a,b}.Concat(crowd).ToArray();
            for(int turn=0;turn<12;turn++)
            {
                if(ambient.IsCancellationRequested||player?.PanelOpen==true||!Reach(a,b)||!Social(a)||!Social(b))break;
                var current=participants[turn%participants.Length];var previous=participants[(turn+participants.Length-1)%participants.Length];
                if(!Available(current)||!Social(current)||(current!=a&&!Reach(a,current)))continue;
                var speaker=current.GetComponent<NpcIdentity>();var listener=previous.GetComponent<NpcIdentity>();if(speaker==null||listener==null)continue;
                var decision=world.Conversations.Assess(speaker,listener.Id,Now,false,turn/2,turn<2,host.World);
                if(decision!=ConversationMind.Decision.Continue)continue;
                world.Conversations.Reinforce(speaker.Id,listener.Id,host.World);
                var request=new DialogueRequest(speaker.Id,listener.Id,speaker.Occupation,
                    new EnvironmentContext(speaker.HomeSettlement,"","","","Socialise"),speaker.Personality,speaker.Emotion,
                    host.World.RelationshipsOf(speaker.Id),Intent.SmallTalk,input,Array.Empty<QuestContext>(),new[]{listener.Id,speaker.HomeSettlement})
                    {SpeakerName=speaker.DisplayName,SpeakerBiography=speaker.Biography,ConversationInitiator=x.Id,SurvivalContext=world.Industry?.DescribeSurvival(current.StableId)};
                var response=await engine.SpeakAsync(request,session,ambient.Token);
                if(ambient.IsCancellationRequested||!Reach(a,b)||!Available(current)||!Social(current))break;
                if(response.Silence){world.Conversations.Refused(speaker.Id,listener.Id,Now);break;}
                spoken.Add(speaker.Id);speech[speaker.Id]=response.Text;speechOwners[speaker.Id]=conversationId;input=response.Text;
                Heard(speaker,listener,speaker.Id,response.Text);
                if(Available(previous)&&Reach(current,previous))Heard(listener,speaker,speaker.Id,response.Text);
                if(response.PositiveWeight.HasValue&&response.NegativeWeight.HasValue&&response.PositiveWeight.Value>0&&response.NegativeWeight.Value>0&&Mathf.Abs(response.PositiveWeight.Value-response.NegativeWeight.Value)<=.1f&&speaker.Personality.Aggression<.65f){world.Conversations.ResolveDisagreement(host.World,speaker,listener.Id,Now,response.PositiveWeight.Value,response.NegativeWeight.Value);break;}
            }
        }
        catch(OperationCanceledException){}
        catch(Exception e){nextScan=Math.Max(nextScan,Now+900);Debug.LogWarning("Resident conversation: "+e.Message);}
        finally
        {
            busy.Remove(x.Id);busy.Remove(y.Id);activeConversations--;
            if(background==ambient)background=null;ambient.Dispose();
            foreach(var id in speechOwners.Where(kv=>kv.Value==conversationId).Select(kv=>kv.Key).ToArray()){speechOwners.Remove(id);speech.Remove(id);}
            if(ax!=null)ax.State.TrySpeech(SpeechAction.Silent);
            if(ay!=null)ay.State.TrySpeech(SpeechAction.Silent);
        }
    }
    void OnDestroy(){CancelApproach();background?.Cancel();lifetime?.Cancel();}
}
