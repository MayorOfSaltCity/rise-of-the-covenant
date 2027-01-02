using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using UnityEngine;
using Covenant.Core;
using Covenant.Characters;
using Covenant.Characters.Actions;
using Covenant.Combat;
using Covenant.Dialogue;
using Covenant.Integration;
using Covenant.Inventory;
using Covenant.Industry;
using Covenant.WorldMemory;

public sealed class IrenInteraction : MonoBehaviour
{
    CharacterActions actions;
    Combatant actor;
    AttackController attacks;
    AttackDefinition fist;
    InventoryOwner owner;
    PopulationMember target, partner;
    PopulationStreamer streamer;
    float nextScan; int turns;
    const float ConversationIdleSeconds=45f;
    float conversationIdle;
    void TouchConversation(){conversationIdle=0;}
    Guid conversationId;
    bool npcInitiated,hasRetry,failedOpening,failedChoicesOnly;
    string[] playerChoices=Array.Empty<string>();
    string failedMessage="";
    PopulationMember incoming;
    CancellationTokenSource invitationToken;
    System.Threading.Tasks.Task<GeneratedDialogue> invitation;
    ConversationSession invitationSession;
    string invitationPreview="";
    string liveReply="";
    public bool IsConversingWith(PopulationMember npc)=>PanelOpen&&panel=="Talk"&&partner==npc;
    bool CanContinueTalk(PopulationMember npc)
    {
        if(!IsConversingWith(npc)||npc==null||!npc.IsPresented||!npc.isActiveAndEnabled)return false;
        var combat=npc.GetComponent<Combatant>();return combat==null||combat.Active;
    }
    public bool HasIncoming(PopulationMember npc)=>incoming==npc&&!PanelOpen;
    public bool CanReceiveNpcConversation=>!PanelOpen&&incoming==null&&actions!=null&&actions.Condition.Conscious&&GameLifecycle.Instance!=null&&GameLifecycle.Instance.Modes.AcceptsMovement;
    string panel="", reply="", status="";
    Vector2 scroll;
    GUIStyle replyButtonStyle;
    ConversationSession session;
    CancellationTokenSource pending;
    static readonly HttpClient http=new HttpClient{Timeout=TimeSpan.FromSeconds(60)};
    readonly List<ItemDefinition> definitions=new();
    ItemCatalogue catalogue;
    public bool PanelOpen=>panel!="";
    void Start()
    {
        actions=GetComponent<CharacterActions>();actor=GetComponent<Combatant>();
        attacks=GetComponent<AttackController>();if(attacks==null)attacks=gameObject.AddComponent<AttackController>();
        fist=ScriptableObject.CreateInstance<AttackDefinition>();fist.Damage=8;fist.Reach=1.6f;fist.Radius=.45f;
        streamer=FindFirstObjectByType<PopulationStreamer>();
        owner=GetComponent<InventoryOwner>();if(owner==null)owner=gameObject.AddComponent<InventoryOwner>();
        if(owner.Inventory==null)
        {
            catalogue=ScriptableObject.CreateInstance<ItemCatalogue>();
            foreach(Good good in Enum.GetValues(typeof(Good)))if(good!=Good.Count)
            {
                var item=ScriptableObject.CreateInstance<ItemDefinition>();item.Id="industry."+good;item.DisplayName=good.ToString();
                item.MaxStack=20;item.Weight=1;item.BaseValue=5;item.Kind=ItemKind.Material;if(good==Good.Food||good==Good.Fish||good==Good.Water){item.Kind=ItemKind.Consumable;item.Food=good==Good.Water?0:40;item.Water=good==Good.Water?60:0;}else if(good==Good.Mead){item.Kind=ItemKind.Consumable;item.Food=0;item.Water=10;item.BaseValue=8;}definitions.Add(item);
            }
            catalogue.Configure(definitions.ToArray());owner.ConfigureRuntime("CH001",catalogue);owner.Inventory.Credit(25);owner.Inventory.Add("industry.Food",2);owner.Inventory.Add("industry.Water",2);
        }
        var consumable=GetComponent<InventoryConsumable>();if(consumable==null)consumable=gameObject.AddComponent<InventoryConsumable>();consumable.Configure(owner);
    }
    bool Reach(PopulationMember npc)=>Reach(npc,2.5f);
    bool Reach(PopulationMember npc,float range)
    {
        if(npc==null||!npc.IsPresented||!npc.isActiveAndEnabled||npc.gameObject==gameObject||Vector3.Distance(transform.position,npc.transform.position)>range)return false;
        var combat=npc.GetComponent<Combatant>();if(combat!=null&&!combat.Active)return false;
        var from=transform.position+Vector3.up;var to=npc.transform.position+Vector3.up;
        foreach(var hit in Physics.RaycastAll(from,(to-from).normalized,Vector3.Distance(from,to),~0,QueryTriggerInteraction.Ignore))
            if(!hit.collider.transform.IsChildOf(transform) && hit.collider.GetComponentInParent<PopulationMember>()!=npc && hit.collider.GetComponentInParent<PopulationMember>()!=GetComponent<PopulationMember>())return false;
        return true;
    }
    void Update()
    {
        var life=GameLifecycle.Instance;
        if(actions==null||life==null||!life.Modes.AcceptsMovement||!actions.Condition.Conscious){Close();return;}
        if(PanelOpen)
        {
            if(Input.GetKeyDown(KeyCode.Escape))Close();
            else if(panel=="Talk")
            {
                if(!CanContinueTalk(partner))Close();
                else if(pending!=null)TouchConversation(); // model latency is never player inactivity
                else
                {
                    conversationIdle+=Time.unscaledDeltaTime;
                    if(conversationIdle>=ConversationIdleSeconds){status="Conversation ended after 45 seconds of inactivity.";Close();}
                }
            }
            else if(!Reach(partner)){status="Resident is no longer reachable.";Close();}
            return;
        }
        if(Time.time>=nextScan)
        {
            nextScan=Time.time+.2f;
            target=FindObjectsByType<PopulationMember>(FindObjectsSortMode.None).Where(n=>Reach(n))
                .OrderBy(n=>(n.transform.position-transform.position).sqrMagnitude).FirstOrDefault();
        }
        // The NPC's social controller requests a specific encounter. Nearest-resident scanning is only for manual actions.
        if(Input.GetKeyDown(KeyCode.E))
        {
            if(incoming!=null&&Reach(incoming)){OpenFor("Talk",incoming,true);}
            else if(!CollectWildlife()&&!DrawWellWater())Open("Talk");
        }
        if(Input.GetKeyDown(KeyCode.T))Open("Trade");
        if(Input.GetKeyDown(KeyCode.F))Attack();
    }
    bool Merchant(PopulationMember npc)=>npc!=null&&npc.Sheet!=null&&streamer?.Roster!=null&&streamer.Roster.OccupationOf(npc.Sheet.StableId)==PopulationOccupation.Merchant;
    public bool ReserveNpcConversation(PopulationMember npc)
    {
        if(!CanReceiveNpcConversation||npc==null||!npc.isActiveAndEnabled)return false;
        incoming=npc;invitationPreview="";invitationToken=new CancellationTokenSource();invitationSession=new ConversationSession();invitation=PrepareInvitation(npc,invitationSession,invitationToken.Token);return true;
    }
    public void CancelNpcConversation(PopulationMember npc){if(incoming==npc){incoming=null;invitationToken?.Cancel();invitationToken?.Dispose();invitationToken=null;invitation=null;invitationSession=null;}}
    public bool ReceiveNpcConversation(PopulationMember npc)
    {
        if(!HasIncoming(npc)||!Reach(npc)||GameLifecycle.Instance==null||!GameLifecycle.Instance.Modes.AcceptsMovement)return false;
        return false; // Arrival is an invitation, never automatic acceptance.
    }
    void Open(string kind)=>OpenFor(kind,target,false);
    bool OpenFor(string kind,PopulationMember requested,bool initiated)
    {
        if(PanelOpen||!Reach(requested)){status="Move closer to a resident.";return false;}
        if(kind=="Trade"&&!Merchant(requested)){status="This resident is not a merchant.";return false;}
        // A foreground encounter takes priority over ambient NPC-to-NPC chatter.
        if(kind=="Talk")streamer?.Social?.PauseForPlayer();
        if(kind=="Talk"&&streamer?.Conversations==null){Debug.LogWarning("Dialogue world memory unavailable.");status="Conversation unavailable.";return false;}
        if(incoming!=null&&incoming!=requested)incoming.GetComponent<PopulationLife>()?.EndPlayerConversation(this);
        var prepared=initiated&&incoming==requested?invitation:null;
        var preparedSession=invitationSession;var preparedToken=invitationToken;
        if(!initiated&&incoming!=null)CancelNpcConversation(incoming);
        incoming=null;invitation=null;invitationSession=null;invitationToken=null;
        partner=requested;turns=0;panel=kind;PlayerInteractionState.PanelOpen=true;status="";reply="";playerChoices=Array.Empty<string>();session=new ConversationSession();
        conversationId=Guid.NewGuid();npcInitiated=initiated;hasRetry=false;
        TouchConversation();
        if(kind=="Talk")
        {
            partner.GetComponent<PopulationLife>()?.HoldPlayerConversation(this);
            streamer.Conversations.MarkEncounter(partner.StableId,"CH001",Now);
            if(initiated&&prepared!=null){session=preparedSession;AcceptInvitation(prepared,preparedToken,requested,conversationId);}
            else if(initiated)Speak("",true);
            else Speak("",true,choicesOnly:true); // generate openings; none are spoken until selected
        }
        return true;
    }
    async System.Threading.Tasks.Task<GeneratedDialogue> PrepareInvitation(PopulationMember resident,ConversationSession preparedSession,CancellationToken ct)
    {
        try
        {
            var npc=resident.GetComponent<NpcIdentity>();var host=FindFirstObjectByType<NpcWorldHost>();
            if(npc==null||host==null)return null;
            using var deadline=CancellationTokenSource.CreateLinkedTokenSource(ct);
            deadline.CancelAfter(TimeSpan.FromSeconds(45));
            if(streamer.Social!=null){streamer.Social.PauseForPlayer();await streamer.Social.WaitForPlayerInference(deadline.Token);}
            var settings=PopulationDialogueSettings.Read();
            var model=new LocalLanguageModel(http,settings.endpoint,settings.model,()=>deadline.CancelAfter(TimeSpan.FromSeconds(45)),text=>{if(!ct.IsCancellationRequested&&text!=null){invitationPreview=text;if(partner==resident&&npcInitiated&&PanelOpen)liveReply=text;}});
            var request=new DialogueRequest(npc.Id,"CH001",npc.Occupation,new EnvironmentContext(npc.HomeSettlement,"","",QuestWorldClock.SimulationTimestamp.ToString("HH:mm"),resident.GetComponent<PopulationLife>()?.Activity??""),npc.Personality,npc.Emotion,streamer.Conversations.RelationshipsFor(host.World,npc.Id,"CH001"),Intent.Greeting,"",Array.Empty<QuestContext>(),new[]{"CH001",npc.HomeSettlement})
            {SpeakerName=npc.DisplayName,SpeakerBiography=npc.Biography,ConversationInitiator=npc.Id,OfferPlayerChoices=true,SurvivalContext=streamer.Industry?.DescribeSurvival(resident.StableId)};
            return await new DialogueEngine(host.World.Memory,model).SpeakAsync(request,preparedSession,deadline.Token);
        }
        catch(Exception){return null;}
    }
    async void AcceptInvitation(System.Threading.Tasks.Task<GeneratedDialogue> prepared,CancellationTokenSource token,PopulationMember resident,Guid id)
    {
        pending=token;liveReply=invitationPreview;
        try
        {
            var response=await prepared;
            if(token.IsCancellationRequested||pending!=token||conversationId!=id||partner!=resident)return;
            pending=null;
            if(response==null){session=new ConversationSession();Speak("",true);return;}
            if(response.Silence){liveReply="";status=resident.DisplayName+" has nothing further to add.";TouchConversation();return;}
            var npc=resident.GetComponent<NpcIdentity>();var host=FindFirstObjectByType<NpcWorldHost>();
            if(npc==null||host==null){Close();return;}
            liveReply="";reply=response.Text;playerChoices=response.PlayerReplies??Array.Empty<string>();
            TouchConversation();
            streamer.Conversations.RecordDialogueTurn(host.World,id,npc.Id,"CH001",npc.HomeSettlement,Now,npc.Id,reply);
        }
        finally{if(pending==token)pending=null;token.Dispose();}
    }
    double Now=>QuestWorldClock.SimulationTimestamp.ToUnixTimeSeconds();
    bool Permit(NpcIdentity npc,string message)
    {
        var mind=streamer?.Conversations;if(mind==null)return false;
        // Once the exchange is accepted, short turn-count/personality budgets do not
        // dismiss the resident. Player dismissal or the idle timer owns its lifetime.
        if(turns>0){turns++;TouchConversation();return true;}
        var decision=mind.Assess(npc,"CH001",Now,partner.GetComponent<PopulationLife>()?.IndustryWorking==true,turns,turns==0,FindFirstObjectByType<NpcWorldHost>()?.World);
        if(decision==ConversationMind.Decision.Continue){turns++;return true;}
        var host=FindFirstObjectByType<NpcWorldHost>();
        if(decision!=ConversationMind.Decision.Refuse)
            mind.Remember(host?.World,npc.Id,"CH001",npc.HomeSettlement,Now,"Personal boundaries",decision.ToString(),-3,message);
        if(decision==ConversationMind.Decision.Report)
            streamer.Government.SubmitReport("harassment:"+Guid.NewGuid(),npc.HomeSettlement,CivicIncidentKind.Harassment,"CH001",npc.Id,npc.Id);
        if(decision==ConversationMind.Decision.Fight)
        {
            var will=streamer.FreeWill.Get(npc.Id);
            if(will!=null){will.Action=FreeWillController.Intent.Fight;will.Opponent="CH001";will.Until=(long)(Now/3600)+1;will.Armed=false;}
        }
        Debug.Log($"Dialogue response declined: {npc.Id} {decision}; awaiting player dismissal or inactivity timeout.");
        status=npc.DisplayName+" does not wish to continue speaking.";
        playerChoices=Array.Empty<string>();TouchConversation();return false;
    }
    async void Speak(string message,bool opening=false,bool retry=false,bool choicesOnly=false,int tone=-1)
    {
        if(pending!=null||!CanContinueTalk(partner)||(!opening&&string.IsNullOrWhiteSpace(message)))return;
        var npc=partner.GetComponent<NpcIdentity>();
        var host=FindFirstObjectByType<NpcWorldHost>();
        if(npc==null||host==null||streamer?.Conversations==null){Debug.LogWarning("Dialogue context unavailable.");status="Conversation unavailable.";return;}
        if(!choicesOnly&&!retry&&(!opening||!npcInitiated)&&!Permit(npc,message))return;
        TouchConversation();
        var turnSession=session;var id=conversationId;var mind=streamer.Conversations;var resident=partner;
        // The speaking player was physically present and heard. Store the statement as an utterance,
        // not as a verified world fact, even if inference fails. Retrying must not record it twice.
        if(!choicesOnly&&!opening&&!retry)
        {
            mind.RecordDialogueTurn(host.World,id,npc.Id,"CH001",npc.HomeSettlement,Now,"CH001",message);
            int change=tone==0?2:tone==1?0:tone==2?-2:tone==3?-4:0;
            mind.RecordTrust(host.World,npc.Id,"CH001",npc.HomeSettlement,Now,change,"Player dialogue: "+message);
        }
        var token=new CancellationTokenSource();pending=token;hasRetry=false;liveReply="";
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(token.Token);
        deadline.CancelAfter(TimeSpan.FromSeconds(45)); // rolling inactivity deadline, never advances the world clock
        status="";
        try
        {
            if(streamer.Social!=null)
            {
                streamer.Social.PauseForPlayer();
                await streamer.Social.WaitForPlayerInference(deadline.Token);
            }
            deadline.Token.ThrowIfCancellationRequested();
            // Deliberately keep inference phases out of the player's dialogue.
            var settings=PopulationDialogueSettings.Read();
            mind.Reinforce(npc.Id,"CH001",host.World);
            deadline.CancelAfter(TimeSpan.FromSeconds(45));
            var model=new LocalLanguageModel(http,settings.endpoint,settings.model,()=>deadline.CancelAfter(TimeSpan.FromSeconds(45)),text=>{if(!choicesOnly&&!token.IsCancellationRequested&&pending==token&&conversationId==id&&text!=null)liveReply=text;});
            if(choicesOnly)
            {
                var generated=await PlayerResponseChoices.OpeningAsync(model,"Iren",npc.DisplayName,npc.HomeSettlement,npc.Occupation,deadline.Token);
                if(!token.IsCancellationRequested&&pending==token&&conversationId==id&&CanContinueTalk(partner)&&partner==resident)
                    playerChoices=generated;
                return;
            }
            var engine=new DialogueEngine(host.World.Memory,model);
            var activity=resident.GetComponent<PopulationLife>()?.Activity??"";
            var request=new DialogueRequest(npc.Id,"CH001",npc.Occupation,
                new EnvironmentContext(npc.HomeSettlement,"","",QuestWorldClock.SimulationTimestamp.ToString("HH:mm"),activity),
                npc.Personality,npc.Emotion,mind.RelationshipsFor(host.World,npc.Id,"CH001"),opening?Intent.Greeting:Intent.Curiosity,message,
                Array.Empty<QuestContext>(),new[]{"CH001",npc.HomeSettlement})
                {SpeakerName=npc.DisplayName,SpeakerBiography=npc.Biography,ConversationInitiator=npcInitiated?npc.Id:"CH001",OfferPlayerChoices=true,SurvivalContext=streamer.Industry?.DescribeSurvival(resident.StableId)};
            var response=await engine.SpeakAsync(request,turnSession,deadline.Token);
            if(!token.IsCancellationRequested&&pending==token&&conversationId==id&&CanContinueTalk(partner)&&partner==resident)
            {
                if(response.Silence){mind.Refused(npc.Id,"CH001",Now);status=npc.DisplayName+" has nothing further to add.";playerChoices=Array.Empty<string>();TouchConversation();}
                else
                {
                    status="";reply=response.Text;playerChoices=response.PlayerReplies??Array.Empty<string>();
                    TouchConversation();
                    mind.RecordDialogueTurn(host.World,id,npc.Id,"CH001",npc.HomeSettlement,Now,npc.Id,reply);
                    if(response.PositiveWeight.HasValue&&response.NegativeWeight.HasValue&&response.PositiveWeight.Value>0&&response.NegativeWeight.Value>0&&Mathf.Abs(response.PositiveWeight.Value-response.NegativeWeight.Value)<=.1f&&npc.Personality.Aggression<.65f)
                    {mind.ResolveDisagreement(host.World,npc,"CH001",Now,response.PositiveWeight.Value,response.NegativeWeight.Value);status=npc.DisplayName+": "+reply;}
                }
            }
        }
        catch(OperationCanceledException) when(token.IsCancellationRequested){}
        catch(Exception ex)
        {
            if(!token.IsCancellationRequested&&pending==token&&conversationId==id&&CanContinueTalk(partner))
            {
                failedMessage=message;failedOpening=opening;failedChoicesOnly=choicesOnly;hasRetry=true;
                status="Conversation unavailable. Try again.";
                Debug.LogWarning((deadline.IsCancellationRequested?"Dialogue inference timed out: ":"Dialogue service: ")+ex.Message);
            }
        }
        finally{if(pending==token)pending=null;token.Dispose();}
    }
    enum MerchantSpecialty { Provisions, Drinks, Metal, Textiles, Building, General }
    MerchantSpecialty Specialty(PopulationMember npc)
    {
        // Stable assignment, independent of frame order and random runtime hashes.
        var peers=FindObjectsByType<PopulationMember>(FindObjectsInactive.Include,FindObjectsSortMode.None)
            .Where(n=>Merchant(n)&&n.Sheet.Settlement==npc.Sheet.Settlement)
            .OrderBy(n=>n.StableId,StringComparer.Ordinal).ToArray();
        if(peers.Length<=1)return MerchantSpecialty.General;
        int index=Array.IndexOf(peers,npc);
        return index<0?MerchantSpecialty.General:(MerchantSpecialty)(index%6);
    }
    bool Offers(PopulationMember npc,Good good)
    {
        switch(Specialty(npc))
        {
            case MerchantSpecialty.Provisions:return good==Good.Food||good==Good.Fish||good==Good.Grain||good==Good.Honey||good==Good.Water;
            case MerchantSpecialty.Drinks:return good==Good.Water||good==Good.Mead;
            case MerchantSpecialty.Metal:return good==Good.Iron||good==Good.Bronze||good==Good.Ore||good==Good.CopperOre||good==Good.TinOre||good==Good.GoldOre||good==Good.Gilt||good==Good.Charcoal||good==Good.Slag;
            case MerchantSpecialty.Textiles:return good==Good.Fiber||good==Good.Cloth;
            case MerchantSpecialty.Building:return good!=Good.Count&&!OffersCategoryOther(good);
            default:return good!=Good.Count;
        }
    }
    bool OffersCategoryOther(Good good)=>good==Good.Food||good==Good.Fish||good==Good.Grain||good==Good.Honey||good==Good.Water||good==Good.Mead||good==Good.Iron||good==Good.Bronze||good==Good.Ore||good==Good.CopperOre||good==Good.TinOre||good==Good.GoldOre||good==Good.Gilt||good==Good.Charcoal||good==Good.Slag||good==Good.Fiber||good==Good.Cloth;
    void Trade(Good good,int price,bool buy)
    {
        if(!Reach(partner)||!Merchant(partner)||!Offers(partner,good)){status="Merchant unavailable or does not trade this good.";return;}
        if(!streamer.Industry.PlayerTrade(partner.Sheet.Settlement,good,owner.Inventory,price,buy)){status="Trade refused";return;}
        var npc=partner.GetComponent<NpcIdentity>();
        if(npc!=null)streamer.Conversations.CompleteTrade(FindFirstObjectByType<NpcWorldHost>()?.World,npc.Id,"CH001",npc.HomeSettlement,Now,good.ToString(),price,buy);
        status=buy?"Purchased":"Sold";
    }
    bool CollectWildlife()
    {
        var wildlife=streamer?.Industry?.Wildlife;
        if(wildlife==null||!wildlife.HasCarcass(transform))return false;
        int portions=wildlife.CollectMeat(transform,owner?.Inventory);
        status=portions>0?"Collected "+portions+" food portions.":"Cannot carry more food.";
        return true;
    }
    void Attack()
    {
        var animal=streamer?.Industry?.Wildlife?.NearbyTarget(transform,2.5f);
        var resident=Reach(target)?target.GetComponent<Combatant>():null;
        var enemy=animal!=null&&(resident==null||
            Vector3.Distance(transform.position,animal.transform.position)<Vector3.Distance(transform.position,resident.transform.position))?animal:resident;
        if(enemy==null||!enemy.Active){status="No reachable opponent.";return;}
        if(attacks.Busy)return;
        var direction=enemy.transform.position-transform.position;direction.y=0;
        if(direction.sqrMagnitude>.001f)transform.rotation=Quaternion.LookRotation(direction);
        attacks.ConfigurePopulation(actor,enemy);
        status=attacks.Begin(fist)?"Attacking "+(enemy==animal?enemy.name:target.DisplayName):"Cannot attack now.";
    }
    void Close()
    {
        if(incoming!=null)incoming.GetComponent<PopulationLife>()?.EndPlayerConversation(this);
        incoming=null;
        if(partner!=null&&panel=="Talk")
        {
            streamer?.Conversations?.MarkEncounter(partner.StableId,"CH001",Now);
            partner.GetComponent<PopulationLife>()?.EndPlayerConversation(this);
        }
        pending?.Cancel();pending=null;liveReply="";panel="";partner=null;hasRetry=false;playerChoices=Array.Empty<string>();PlayerInteractionState.PanelOpen=false;TouchConversation();
    }
    void CivilianCommands()
    {
        var life=partner!=null?partner.GetComponent<PopulationLife>():null;
        if(life==null||!Reach(partner))return;
        GUILayout.BeginHorizontal();
        int trust=streamer?.RememberedAffinity(partner.StableId,"CH001")??0;
        bool shared=life.TrySharedObjective(out var activity,out var destination);
        if(!life.InPlayerGroup)
        {
            if(life.CanJoinGroup(transform,trust:trust)&&GUILayout.Button("Add to group"))
                status=life.RequestGroupOrder(transform,PopulationLife.CivilianOrder.Follow,trust:trust)?"Joined group":"Resident declines";
            else if(shared&&life.CanJoinGroup(transform,activity,destination,trust)&&GUILayout.Button("Join "+activity+" together"))
                status=life.RequestGroupOrder(transform,PopulationLife.CivilianOrder.Follow,activity:activity,destination:destination,trust:trust)?"Joined group":"Resident declines";
        }
        if(life.InPlayerGroup)
        {
            foreach(var order in new[]{PopulationLife.CivilianOrder.Follow,PopulationLife.CivilianOrder.Wait,PopulationLife.CivilianOrder.Hide,PopulationLife.CivilianOrder.Flee})
                if(GUILayout.Button(order==PopulationLife.CivilianOrder.Wait?"Wait here":order==PopulationLife.CivilianOrder.Hide?"Hide here":order==PopulationLife.CivilianOrder.Follow?"Follow me":"Flee"))
                {if(life.RequestGroupOrder(transform,order)){Close();status="Instruction accepted";}else status="Resident declines";break;}
            if(PanelOpen&&GUILayout.Button("Release from group")){life.RequestGroupOrder(transform,PopulationLife.CivilianOrder.None,true);status="Released";}
        }
        GUILayout.EndHorizontal();
    }
    bool DrawWellWater()
    {
        if(streamer?.Industry==null||!streamer.Industry.PlayerWellNearby(transform.position))return false;
        status=streamer.Industry.PlayerDrawWater(transform.position,owner?.Inventory)?"Collected water":"Well depleted or inventory full";
        return true;
    }
    readonly Dictionary<MerchantSpecialty,Texture2D> merchantIcons=new();
    PopulationMember[] markedMerchants=Array.Empty<PopulationMember>();
    float nextMerchantScan;
    Texture2D MerchantIcon(MerchantSpecialty specialty)
    {
        if(merchantIcons.TryGetValue(specialty,out var cached)&&cached!=null)return cached;
        const int n=96;
        var icon=new Texture2D(n,n,TextureFormat.RGBA32,false);
        icon.name="Merchant "+specialty;icon.filterMode=FilterMode.Bilinear;
        Color gold=new Color(1,.82f,.42f),dark=new Color(.23f,.15f,.09f),light=new Color(.95f,.89f,.72f);
        for(int y=0;y<n;y++)for(int x=0;x<n;x++)
        {
            float u=(x-47.5f)/48f,v=(y-47.5f)/48f;
            bool Box(float a,float b,float w,float h)=>Mathf.Abs(u-a)<w&&Mathf.Abs(v-b)<h;
            bool Oval(float a,float b,float w,float h)=>Mathf.Pow((u-a)/w,2)+Mathf.Pow((v-b)/h,2)<1;
            float radius=u*u+v*v;
            Color pixel=radius<.90f?dark:Color.clear;
            if(radius<.90f&&radius>.76f)pixel=gold;
            switch(specialty)
            {
                case MerchantSpecialty.Provisions:
                    if(Oval(0,-.04f,.68f,.37f))pixel=new Color(.87f,.55f,.23f);
                    for(int i=-1;i<=1;i++)if(Oval(i*.30f+v*.35f,.10f,.055f,.17f))pixel=light;
                    break;
                case MerchantSpecialty.Drinks:
                    if(Oval(.36f,.03f,.28f,.31f)&&!Oval(.36f,.03f,.15f,.19f))pixel=gold;
                    if(Box(-.12f,-.08f,.35f,.40f))pixel=new Color(.65f,.39f,.17f);
                    if(Box(-.12f,.25f,.37f,.09f)||Box(-.12f,-.39f,.37f,.07f))pixel=gold;
                    if(Oval(-.12f,.35f,.37f,.13f))pixel=light;
                    break;
                case MerchantSpecialty.Metal:
                    if(Box(.03f,.19f,.46f,.15f)||Box(.03f,-.02f,.23f,.19f)||Box(.03f,-.28f,.40f,.10f)||(u<-.35f&&u>-.69f&&v>.08f&&v<.32f+(u+.35f)*.65f))pixel=new Color(.72f,.78f,.80f);
                    break;
                case MerchantSpecialty.Textiles:
                    if(Box(0,0,.44f,.48f))pixel=new Color(.56f,.24f,.28f);
                    if(Box(0,.39f,.44f,.08f)||Box(0,-.39f,.44f,.08f)||Box(-.28f,0,.035f,.40f)||Box(.28f,0,.035f,.40f))pixel=gold;
                    break;
                case MerchantSpecialty.Building:
                    for(int row=0;row<3;row++)for(int col=0;col<2;col++)
                        if(Box((col-.5f)*.52f+(row%2==1?.10f:0),(row-1)*.29f,.24f,.12f))pixel=new Color(.78f,.42f,.28f);
                    break;
                default:
                    if(Oval(0,-.18f,.57f,.46f)||Box(0,.39f,.26f,.20f))pixel=new Color(.66f,.40f,.16f);
                    if(Box(0,.23f,.34f,.06f)||Oval(0,-.18f,.21f,.21f))pixel=gold;
                    break;
            }
            icon.SetPixel(x,y,pixel);
        }
        icon.Apply();merchantIcons[specialty]=icon;return icon;
    }
    void DrawMerchantMarkers()
    {
        if(Event.current.type!=EventType.Repaint)return;
        var cam=Camera.main;if(cam==null)return;
        if(Time.unscaledTime>=nextMerchantScan)
        {
            nextMerchantScan=Time.unscaledTime+.5f;
            markedMerchants=FindObjectsByType<PopulationMember>(FindObjectsSortMode.None).Where(Merchant).ToArray();
        }
        foreach(var npc in markedMerchants)
        {
            if(npc==null||!npc.IsPresented||!npc.isActiveAndEnabled||!Merchant(npc))continue;
            var combat=npc.GetComponent<Combatant>();if(combat!=null&&!combat.Active)continue;
            var pos=npc.transform.position+Vector3.up*2.15f;
            float distance=Vector3.Distance(cam.transform.position,pos);
            if(distance>35)continue;
            var screen=cam.WorldToScreenPoint(pos);
            if(screen.z<=0||screen.x<0||screen.x>Screen.width||screen.y<0||screen.y>Screen.height)continue;
            bool blocked=false;
            foreach(var hit in Physics.RaycastAll(cam.transform.position,(pos-cam.transform.position).normalized,distance,~0,QueryTriggerInteraction.Ignore))
                if(!hit.collider.transform.IsChildOf(transform)&&hit.collider.GetComponentInParent<PopulationMember>()!=npc){blocked=true;break;}
            if(blocked)continue;
            var old=GUI.color;GUI.color=new Color(1,1,1,Mathf.Clamp01((35-distance)/10));
            float size=Mathf.Clamp(52-distance,24,42);
            GUI.DrawTexture(new Rect(screen.x-size/2,Screen.height-screen.y-size/2,size,size),MerchantIcon(Specialty(npc)));
            GUI.color=old;
        }
    }
    void OnGUI()
    {
        if(actions==null||GameLifecycle.Instance==null||!GameLifecycle.Instance.Modes.AcceptsMovement)return;
        if(!PanelOpen)
        {
            DrawMerchantMarkers();
            GUILayout.BeginArea(new Rect(Screen.width*.34f,Screen.height-115,Screen.width*.32f,110),GUI.skin.box);
            var wildlife=streamer?.Industry?.Wildlife;
            var animal=wildlife?.NearbyTarget(transform,2.5f);
            bool corpse=wildlife?.HasCarcass(transform)==true;
            GUILayout.Label(target!=null?target.DisplayName:animal!=null?animal.name:corpse?"Animal carcass":"Approach a resident or animal");
            if(target!=null){GUILayout.BeginHorizontal();if(GUILayout.Button("Talk [E]"))Open("Talk");if(GUILayout.Button("Trade [T]"))Open("Trade");if(GUILayout.Button("Attack [F]"))Attack();GUILayout.EndHorizontal();}
            if(target==null&&animal!=null&&GUILayout.Button("Hunt [F]"))Attack();
            if(corpse&&GUILayout.Button("Collect meat [E]"))CollectWildlife();
            if(streamer?.Industry?.PlayerWellNearby(transform.position)==true&&GUILayout.Button("Draw water [E]"))DrawWellWater();
            if(incoming!=null&&Reach(incoming)&&GUILayout.Button(incoming.DisplayName+" wants to talk [E]"))OpenFor("Talk",incoming,true);
            GUILayout.Label(status);GUILayout.EndArea();return;
        }
        var dialogueArea=new Rect(Screen.width*.2f,Screen.height*.15f,Screen.width*.6f,Screen.height*.7f);
        if(panel=="Talk"&&dialogueArea.Contains(Event.current.mousePosition)&&
            (Event.current.type==EventType.MouseDown||Event.current.type==EventType.ScrollWheel||Event.current.type==EventType.KeyDown))TouchConversation();
        GUILayout.BeginArea(dialogueArea,GUI.skin.box);
        GUILayout.Label(partner!=null?partner.DisplayName:"Resident");
        if(panel=="Talk")
        {
            GUILayout.Label(pending!=null&&!string.IsNullOrEmpty(liveReply)?liveReply:reply);
            CivilianCommands();
            // The four options are actual model-produced lines, ordered by tone.
            if(pending==null&&playerChoices.Length==4)
            {
                if(replyButtonStyle==null)replyButtonStyle=new GUIStyle(GUI.skin.button){wordWrap=true};
                for(int i=0;i<playerChoices.Length;i++)
                    if(GUILayout.Button(playerChoices[i],replyButtonStyle,GUILayout.MinHeight(42)))
                    {string choice=playerChoices[i];playerChoices=Array.Empty<string>();Speak(choice,tone:i);break;}
            }
            if(pending==null&&partner!=null&&owner?.Inventory!=null&&streamer?.Industry!=null&&Reach(partner))
            {
                GUILayout.BeginHorizontal();
                foreach(var good in new[]{Good.Food,Good.Fish,Good.Water})if(owner.Inventory.Quantity("industry."+good)>0&&GUILayout.Button("Give "+good))
                {status=streamer.Industry.PlayerGift(partner.StableId,good,owner.Inventory)?"Shared "+good:"Cannot accept more "+good;}
                GUILayout.EndHorizontal();
            }
            if(hasRetry&&pending==null&&GUILayout.Button("Retry"))Speak(failedMessage,failedOpening,true,failedChoicesOnly);
        }
        else if(streamer?.Industry!=null&&owner?.Inventory!=null&&partner?.Sheet!=null)
        {
            GUILayout.Label(Specialty(partner)+" merchant | Gold: "+owner.Inventory.Gold);scroll=GUILayout.BeginScrollView(scroll);
            foreach(Good good in Enum.GetValues(typeof(Good)))if(Offers(partner,good))
            {
                string id="industry."+good;var item=owner.Catalogue.Find(id);if(item==null)continue;
                int stock=streamer.Industry.QuantityAt(partner.Sheet.Settlement,good);
                int price=good==Good.Food||good==Good.Fish||good==Good.Water?streamer.Industry.FoodPrice(partner.Sheet.Settlement,good):Mathf.Max(1,item.BaseValue+(stock<10?3:0));
                GUILayout.BeginHorizontal();GUILayout.Label(good+" | Stock "+stock+" | Owned "+owner.Inventory.Quantity(id));
                if(GUILayout.Button("Buy "+price))Trade(good,price,true);
                if(GUILayout.Button("Sell "+Mathf.Max(1,price-2)))Trade(good,Mathf.Max(1,price-2),false);
                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();
        }
        if(pending==null)GUILayout.Label(status);if(GUILayout.Button(panel=="Talk"?"Dismiss":"Close"))Close();GUILayout.EndArea();
    }
    void OnDisable(){if(incoming!=null)CancelNpcConversation(incoming);Close();}
    void OnDestroy(){foreach(var icon in merchantIcons.Values)if(icon!=null)Destroy(icon);merchantIcons.Clear();if(fist!=null)Destroy(fist);foreach(var item in definitions)Destroy(item);if(catalogue!=null)Destroy(catalogue);}
}

internal static class PopulationDialogueSettings
{
    static string ReadSetting(string key,string fallback)
    {
        string value=Environment.GetEnvironmentVariable(key);
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
        // Unity Hub may already have been running when Environments.ps1 set User variables.
        if(string.IsNullOrWhiteSpace(value))value=Environment.GetEnvironmentVariable(key,EnvironmentVariableTarget.User);
#endif
        return string.IsNullOrWhiteSpace(value)?fallback:value;
    }
    public static (Uri endpoint,string model) Read()
    {
        var endpoint=new Uri(ReadSetting("COVENANT_DIALOGUE_ENDPOINT","http://127.0.0.1:11434/v1/chat/completions"));
        if(!endpoint.IsLoopback)throw new InvalidOperationException("Dialogue must use a local model endpoint.");
        return (endpoint,ReadSetting("COVENANT_DIALOGUE_MODEL","qwen2.5:3b"));
    }
}
