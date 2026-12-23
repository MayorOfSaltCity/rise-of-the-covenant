using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Net.Http;
using UnityEngine;
using Covenant.Characters;
using Covenant.Characters.Actions;
using Covenant.Combat;
using Covenant.Core;
using Covenant.Dialogue;
using Covenant.Industry;
using Covenant.Integration;
using Covenant.Inventory;
using Covenant.Quests;
using Covenant.WorldMemory;

/// <summary>One player adapter for the actual streamed NPCs, world warehouse, and existing journal/combat engines.</summary>
[DisallowMultipleComponent]
public sealed class PlayerWorldInteraction:MonoBehaviour,ICombatEmotionSource
{
    PopulationStreamer world;
    CharacterActions actions;
    Combatant actor;
    PlayerMotionInput input;
    AttackController attacks;
    CombatDodge dodge;
    InventoryOwner owner;
    NpcIdentity playerIdentity;
    PopulationMember target;
    NpcConversationEndpoint endpoint;
    ConversationSession conversation;
    string panel="",notice="",message="",reply="";
    Vector2 scroll;
    float nextSelection,lastCombat;
    AttackDefinition light,heavy;
    WeaponDefinition unarmed;
    ItemCatalogue runtimeCatalogue;
    readonly List<ItemDefinition> runtimeItems=new();
    CancellationTokenSource pending;
    [SerializeField] string localDialogueEndpoint,localDialogueModel;
    readonly HttpClient dialogueHttp=new HttpClient{Timeout=TimeSpan.FromSeconds(12)};
    public PopulationMotionTask AnimationTask=>attacks!=null&&attacks.Busy?
        (attacks.CurrentAttack==heavy?PopulationMotionTask.AttackHeavy:PopulationMotionTask.AttackLight):
        endpoint!=null?PopulationMotionTask.Listen:PopulationMotionTask.None;
    bool InGame=>GameLifecycle.Instance!=null&&GameLifecycle.Instance.Modes.AcceptsMovement&&actor!=null&&actor.Active;

    public void Configure(PopulationStreamer population,CharacterActions condition,Combatant combat,PlayerMotionInput controls,CharacterMotion motion,PopulationMember member)
    {
        world=population;actions=condition;actor=combat;input=controls;
        if(!TryGetComponent<NpcIdentity>(out playerIdentity))playerIdentity=gameObject.AddComponent<NpcIdentity>();
        playerIdentity.ConfigureCharacterSheet("CH001","CH001","Iren",member?.Sheet?.Biography,member?.Sheet?.Settlement);
        EnsurePlayerMind();
        if(!TryGetComponent<AttackController>(out attacks))attacks=gameObject.AddComponent<AttackController>();
        light=ScriptableObject.CreateInstance<AttackDefinition>();light.Damage=9;light.Stamina=6;light.Reach=1.55f;light.Radius=.36f;light.Windup=.17f;light.Recovery=.45f;
        heavy=ScriptableObject.CreateInstance<AttackDefinition>();heavy.Damage=19;heavy.Stamina=14;heavy.Reach=1.9f;heavy.Radius=.43f;heavy.Windup=.36f;heavy.Recovery=.7f;
        unarmed=ScriptableObject.CreateInstance<WeaponDefinition>();unarmed.Light=light;unarmed.Heavy=heavy;
        attacks.ConfigurePlayer(actor,null,unarmed);
        if(!TryGetComponent<CombatDodge>(out dodge))dodge=gameObject.AddComponent<CombatDodge>();dodge.Configure(actor,motion);
        if(!TryGetComponent<InventoryOwner>(out owner))owner=gameObject.AddComponent<InventoryOwner>();
        if(owner.Inventory==null)
        {
            runtimeCatalogue=ScriptableObject.CreateInstance<ItemCatalogue>();
            foreach(Good good in Enum.GetValues(typeof(Good)))
            {
                if(good==Good.Count||good==Good.Slag)continue;
                var d=ScriptableObject.CreateInstance<ItemDefinition>();d.Id=SettlementIndustry.ItemId(good);
                d.DisplayName=good.ToString();d.Description="A unit of "+good+" from the settlement economy.";
                d.Kind=good==Good.Food||good==Good.Water||good==Good.Fish?ItemKind.Consumable:ItemKind.Material;
                d.Weight=good==Good.Water ? .5f : (good==Good.Food||good==Good.Fish ? .3f : 1);d.MaxStack=32;d.BaseValue=SettlementIndustry.BasePrice(good);
                d.Food=good==Good.Food||good==Good.Fish?35:0;d.Water=good==Good.Water?50:0;runtimeItems.Add(d);
            }
            runtimeCatalogue.Configure(runtimeItems.ToArray());owner.ConfigureRuntime("CH001",runtimeCatalogue,30,SettlementIndustry.ItemId(Good.Food),SettlementIndustry.ItemId(Good.Water));
        }
        if(!TryGetComponent<InventoryConsumable>(out var consume))consume=gameObject.AddComponent<InventoryConsumable>();consume.Configure(owner);
        actor.DamageReceived+=Hit;
    }

    void EnsurePlayerMind()
    {
        if(world?.Mind!=null&&playerIdentity!=null&&!world.Mind.IsRegistered("CH001"))
            world.Mind.Register("CH001",playerIdentity.Personality,Array.Empty<Relationship>());
    }
    public CombatEmotion ReadEmotion()
    {
        var m=playerIdentity==null?default:playerIdentity.Emotion;
        return new CombatEmotion(m.Anger,m.Fear,m.Grief,.5f,.55f);
    }
    void Hit(Combatant attacker,Combatant victim,float damage,bool defeated)
    {
        if(attacker==null||damage<=0)return;Close();
        if(!defeated){GameLifecycle.Instance?.Enter(GameMode.Combat);lastCombat=Time.time;}
        EnsurePlayerMind();
        var source=attacker.GetComponent<NpcIdentity>();
        if(world?.Mind!=null&&source!=null&&world.Mind.IsRegistered("CH001"))
        {
            var id=Guid.NewGuid();var at=QuestWorldClock.SimulationTimestamp;
            world.Mind.Memory.Add(new Memory(id,source.Id,"CH001",source.HomeSettlement??"",at,"Iren was struck by "+source.DisplayName));
            world.Mind.Describe("CH001",new MemoryFact(id,FactKind.Harm,source.Id,"CH001",Mathf.Clamp01(damage/100)));
            playerIdentity.SetEmotion(world.Mind.Evaluate("CH001",source.Id,at,.2f,new SituationalContext(.6f,actions.Condition.Stamina/100,.5f,0)));
        }
    }
    public static bool InReach(Transform from,Transform to,float range)
    {
        if(from==null||to==null||!to.gameObject.activeInHierarchy||(from.position-to.position).sqrMagnitude>range*range)return false;
        var origin=from.position+Vector3.up*1.15f;var delta=to.position+Vector3.up*1.15f-origin;
        if(delta.sqrMagnitude<.0001f)return true;
        foreach(var hit in Physics.RaycastAll(origin,delta.normalized,delta.magnitude,~0,QueryTriggerInteraction.Ignore))
            if(!hit.transform.IsChildOf(from)&&!hit.transform.IsChildOf(to))return false;
        return true;
    }
    bool Valid(PopulationMember m,float range)=>m!=null&&m.gameObject!=gameObject&&m.Sheet!=null&&m.GetComponent<Combatant>()?.Active==true&&InReach(transform,m.transform,range);
    PopulationMember Nearest(float range)
    {
        return FindObjectsByType<PopulationMember>(FindObjectsSortMode.None).Where(m=>Valid(m,range)).OrderBy(m=>(m.transform.position-transform.position).sqrMagnitude).FirstOrDefault();
    }
    bool TargetInRange(float range)=>Valid(target,range);
    void Select()
    {
        if(Camera.main!=null)
        {
            var ray=Camera.main.ScreenPointToRay(Input.mousePosition);
            var hit=Physics.RaycastAll(ray,25,~0,QueryTriggerInteraction.Ignore).OrderBy(v=>v.distance).FirstOrDefault(v=>!v.transform.IsChildOf(transform));
            if(hit.collider!=null)
            {
                var m=hit.collider.GetComponentInParent<PopulationMember>();
                if(Valid(m,12)){target=m;return;}
            }
        }
        target=Nearest(2.5f);
    }
    void Update()
    {
        if(input==null)return;
        if(!InGame){if(endpoint!=null)Close();input.InteractionLocked=false;return;}
        var mode=GameLifecycle.Instance.Modes.Current;
        if(endpoint!=null&&(!endpoint.Talking||!endpoint.WillTalk||!TargetInRange(2.5f))){notice="Conversation ended.";Close();}
        if(endpoint!=null&&Input.GetKeyDown(KeyCode.Escape)){Close();return;}
        if(mode==GameMode.Conversation&&endpoint==null)GameLifecycle.Instance.Enter(GameMode.Exploration);
        if(endpoint==null)
        {
            if(Input.GetKeyDown(KeyCode.Tab))target=Nearest(12);
            if(Input.GetMouseButtonDown(0)&&!OverHud())Select();
            if(Time.time>=nextSelection){nextSelection=Time.time+.3f;if(!TargetInRange(12))target=Nearest(2.5f);}
            if(Input.GetKeyDown(KeyCode.E))Talk();
            if(Input.GetKeyDown(KeyCode.F))Attack(false);
            if(Input.GetKeyDown(KeyCode.G))Attack(true);
            if(Input.GetKeyDown(KeyCode.B))Defend(Defence.Block);
            if(Input.GetKeyDown(KeyCode.R))Defend(Defence.Parry);
            if(Input.GetKeyDown(KeyCode.LeftAlt))Dodge();
            if(mode==GameMode.Combat&&Time.time-lastCombat>5&&!attacks.Busy)GameLifecycle.Instance.Enter(GameMode.Exploration);
        }
        input.InteractionLocked=endpoint!=null||attacks.Busy;
    }
    bool OverHud()
    {
        float scale=Mathf.Min(Screen.width/960f,Screen.height/540f);
        if(scale<=0)return true;
        Vector2 p=new Vector2((Input.mousePosition.x-(Screen.width-960*scale)/2)/scale,(Screen.height-Input.mousePosition.y-(Screen.height-540*scale)/2)/scale);
        return new Rect(0,0,322,270).Contains(p)||p.y>=390||Application.isMobilePlatform&&p.x<=280&&p.y>=300||endpoint!=null;
    }
    void Face(PopulationMember m)
    {
        if(m==null)return;var direction=m.transform.position-transform.position;direction.y=0;
        if(direction.sqrMagnitude>.01f)transform.rotation=Quaternion.LookRotation(direction);
    }
    void Attack(bool strong)
    {
        if(!InGame||endpoint!=null||attacks.Busy)return;
        if(!TargetInRange(2.5f))target=Nearest(2.5f);
        if(!TargetInRange(2.5f)){notice="No character within striking range.";return;}
        Face(target);attacks.ConfigurePlayer(actor,target.GetComponent<Combatant>(),unarmed);
        if(strong?attacks.Heavy():attacks.Light())
        {lastCombat=Time.time;GameLifecycle.Instance.Enter(GameMode.Combat);input.InteractionLocked=true;}
        else notice="Cannot attack now.";
    }
    void Defend(Defence defence){if(InGame&&endpoint==null){if(TargetInRange(12))Face(target);if(!actor.Defend(defence,.65f,5))notice="Cannot defend now.";else{lastCombat=Time.time;GameLifecycle.Instance.Enter(GameMode.Combat);}}}
    void Dodge(){if(InGame&&endpoint==null&&!dodge.Begin(Vector2.zero))notice="Cannot dodge now.";}
    void Talk()
    {
        if(!InGame||attacks.Busy)return;if(endpoint!=null){Close();return;}
        if(!TargetInRange(2.5f))target=Nearest(2.5f);
        if(!TargetInRange(2.5f)){notice="Move closer to someone.";return;}
        var candidate=target.GetComponent<NpcConversationEndpoint>();
        if(candidate==null||!actions.BeginConversation(candidate)){notice=target.Sheet.Name+" is not willing to talk right now.";return;}
        endpoint=candidate;Face(target);conversation=new ConversationSession();panel="talk";notice="";reply="";message="";
        GameLifecycle.Instance.Enter(GameMode.Conversation);input.InteractionLocked=true;
        QuestEventBridge.Instance?.Talked(Guid.NewGuid().ToString(),target.Sheet.StableId);
        Say("Hello");
    }
    void Close()
    {
        pending?.Cancel();pending=null;
        if(endpoint!=null)actions?.EndConversation();
        endpoint=null;conversation=null;panel="";if(input!=null)input.InteractionLocked=false;
        if(GameLifecycle.Instance?.Modes.Current==GameMode.Conversation)GameLifecycle.Instance.Enter(GameMode.Exploration);
    }
    string Town=>target?.Sheet?.Settlement;
    PopulationOccupation Role=>world?.Roster==null||target?.Sheet==null?PopulationOccupation.None:world.Roster.OccupationOf(target.Sheet.StableId);
    bool CanTrade=>endpoint!=null&&endpoint.WillTalk&&RuntimeSupplyContracts.CanTrade(Role)&&world.Industry.HasMarket(Town);
    bool CanAct=>InGame&&endpoint!=null&&endpoint.Talking&&endpoint.WillTalk&&TargetInRange(2.5f);
    void Trade(Good good,bool buying)
    {
        if(!CanAct||!CanTrade)return;
        bool ok=world.Industry.Exchange(Town,good,owner.Inventory,buying);notice=ok?(buying?"Bought ":"Sold ")+good:"Transaction unavailable: reserve, coin or carrying capacity.";
        if(ok)
        {
            if(buying)QuestEventBridge.Instance?.Collected(Guid.NewGuid().ToString(),SettlementIndustry.ItemId(good),1);
            Remember(target,"Iren "+(buying?"bought ":"sold ")+good+" through the settlement market.");
        }
    }
    void Remember(PopulationMember npc,string content)
    {
        if(npc?.Sheet==null||world?.Mind==null)return;
        var at=QuestWorldClock.SimulationTimestamp;var id=Guid.NewGuid();
        world.Mind.Memory.Add(new Memory(id,"CH001",npc.Sheet.StableId,npc.Sheet.Settlement??"",at,content));
        world.Mind.Memory.Share(npc.Sheet.StableId,"CH001",id,at);
    }
    // A deterministic local provider keeps conversations usable without an external model.
    // It uses only the contacted resident's observed role, current world state and accessible memories.
    sealed class GroundedModel:ILanguageModel
    {
        readonly string line;readonly Guid[] disclosures;
        public GroundedModel(string value,Guid[] ids){line=value;disclosures=ids;}
        public Task<GeneratedDialogue> GenerateAsync(DialoguePrompt prompt,CancellationToken token)
        {token.ThrowIfCancellationRequested();return Task.FromResult(new GeneratedDialogue(line,disclosures,false));}
    }
    async void Say(string words)
    {
        if(!CanAct||string.IsNullOrWhiteSpace(words)||pending!=null)return;
        words=words.Trim();if(words.Length>300)words=words.Substring(0,300);
        var npc=target;var identity=npc.GetComponent<NpcIdentity>();var mind=world.Mind;
        if(identity==null||mind==null||!mind.IsRegistered(identity.Id)){reply="No dialogue available.";return;}
        var token=new CancellationTokenSource();pending=token;
        try
        {
            var at=QuestWorldClock.SimulationTimestamp;
            var emotion=mind.Evaluate(identity.Id,"CH001",at,.2f,new SituationalContext(0,GetComponent<CharacterActions>().Condition.Stamina/100,.8f,.5f));
            identity.SetEmotion(emotion);
            string lower=words.ToLowerInvariant(),line;
            var role=Role;var town=Town??"";var location=town.Split('/').Last();var activity=npc.GetComponent<PopulationLife>()?.Activity??"Idle";
            var intent=Intent.SmallTalk;Guid[] disclosed=Array.Empty<Guid>();
            if(lower.Contains("trade")||lower.Contains("buy")||lower.Contains("sell")){intent=Intent.Negotiation;line=CanTrade?"I handle supplies from our settlement. Let's see what's available.":"I am not responsible for selling supplies.";}
            else if(lower.Contains("quest")||lower.Contains("help")||lower.Contains("job")){intent=Intent.Curiosity;line="Ask about work; I can only offer commissions I am responsible for.";}
            else if(lower.Contains("work")||lower.Contains("doing"))line=role==PopulationOccupation.None?"I have no assigned trade at the moment.":"I work as "+role+". Right now: "+activity.ToLowerInvariant()+".";
            else if(lower.Contains("where")||lower.Contains("city")||lower.Contains("town"))line="My home is "+location+".";
            else if(lower.Contains("food")||lower.Contains("water")||lower.Contains("suppl")){var good=lower.Contains("water")?Good.Water:Good.Food;line=CanTrade?("The store holds "+world.Industry.QuantityAt(town,good)+" units of "+good+". Some are reserved for residents."):"You should ask a local supplier about the stores.";}
            else if(lower.Contains("remember")||lower.Contains("know me"))
            {
                var known=mind.Memory.Recall(identity.Id,"CH001");
                if(known.Count==0)line="I don't remember meeting you before.";
                else {var recollection=known.Last();line="I remember this: "+recollection.Content;disclosed=new[]{recollection.Id};intent=Intent.Disclosure;}
                if(line.Length>1100){line=line.Substring(0,1100);disclosed=Array.Empty<Guid>();}
            }
            else if(lower.Contains("hello")||lower.Contains("greet")||lower=="hi"){intent=Intent.Greeting;line=emotion.Anger>.35f?"What do you want?":"Greetings, traveller. I am "+identity.DisplayName+".";}
            else line=emotion.Fear>.4f?"I'm worried; I can't help with that right now.":"I don't know enough about that. Ask about my work, supplies, home or memories.";
            var request=new DialogueRequest(identity.Id,"CH001",role.ToString(),new EnvironmentContext(town,"not observed","not observed",at.ToString("HH:mm"),activity),
                identity.Personality,emotion,mind.RelationshipsOf(identity.Id),intent,words,Array.Empty<QuestContext>(),new[]{"CH001",identity.Id});
            request=request with {PoliticalContext="Public local standing order: "+world.Government.OrderFor(town)};
            ILanguageModel provider=new GroundedModel(line,disclosed);
            if(!string.IsNullOrWhiteSpace(localDialogueModel)&&Uri.TryCreate(localDialogueEndpoint,UriKind.Absolute,out var url)&&url.IsLoopback&&(url.Scheme=="http"||url.Scheme=="https"))
                provider=new LocalLanguageModel(dialogueHttp,url,localDialogueModel);
            var engine=new DialogueEngine(mind.Memory,provider);
            GeneratedDialogue response;
            try{response=await engine.SpeakAsync(request,conversation,token.Token);}
            catch(Exception) when(provider is LocalLanguageModel&&!token.IsCancellationRequested)
            {engine=new DialogueEngine(mind.Memory,new GroundedModel(line,disclosed));response=await engine.SpeakAsync(request,conversation,token.Token);}
            // Only acknowledge actual delivered memory content, not just a model-proposed identifier.
            if(pending==token&&CanAct&&!response.Silence)
                foreach(var id in response.Disclosures??Array.Empty<Guid>())
                {
                    var known=mind.Memory.Recall(identity.Id,"CH001").FirstOrDefault(m=>m.Id==id);
                    if(known!=null&&!string.IsNullOrEmpty(known.Content)&&response.Text.Contains(known.Content))
                        engine.ConfirmDisclosure(request,response,id,at);
                }
            if(pending==token&&CanAct&&!response.Silence){reply=response.Text;Remember(npc,"Iren asked: "+words+"; "+identity.DisplayName+" replied: "+reply);}
        }
        catch(OperationCanceledException){}
        catch(Exception ex){if(pending==token)reply="Conversation unavailable: "+ex.Message;}
        finally{if(pending==token)pending=null;token.Dispose();}
    }
    void QuestPanel()
    {
        var journal=QuestJournal.Instance;if(journal==null){GUILayout.Label("Quest journal unavailable.");return;}
        var defs=journal.ForGiver(target.Sheet.StableId);
        bool shown=false;
        foreach(var d in defs)
        {
            var contract=world.Contracts.For(d.Id);if(contract==null)continue;
            var status=journal.Status(d.Id);
            if(status==null&&(!journal.IsAvailable(d.Id)||!world.Contracts.Available(contract)||!CanTrade))continue;
            shown=true;GUILayout.Label(d.Title+" — "+(status?.ToString()??"Available"));GUILayout.Label(d.Description+" Reward: "+contract.Reward+" gold.");
            if(status==null&&GUILayout.Button("Accept delivery")&&CanAct&&world.Contracts.Available(contract))notice=journal.Accept(d.Id,d.GiverId)?"Delivery accepted.":"Cannot accept.";
            if(status==QuestStatus.Active||status==QuestStatus.Ready)
            {
                GUILayout.Label("Carrying: "+owner.Inventory.Quantity(SettlementIndustry.ItemId(contract.Good))+"/"+contract.Quantity);
                if(GUILayout.Button("Deliver goods")&&CanAct){bool ok=world.Contracts.Deliver(contract,d.GiverId,journal,owner.Inventory);notice=ok?"Delivered to the settlement warehouse. Payment received.":"Need the goods, warehouse room and payment funds.";if(ok)Remember(target,"Iren delivered "+contract.Quantity+" units of "+contract.Good+" for the settlement.");}
            }
        }
        if(!shown)GUILayout.Label("No supply commissions available from this resident.");
    }
    void MarketPanel()
    {
        if(!CanTrade){GUILayout.Label("This resident cannot trade right now.");return;}
        GUILayout.Label("Your gold: "+owner.Inventory.Gold+"    Settlement treasury: "+world.Industry.TreasuryAt(Town));
        scroll=GUILayout.BeginScrollView(scroll,GUILayout.Height(225));
        foreach(Good good in Enum.GetValues(typeof(Good)))
        {
            if(good==Good.Count||good==Good.Slag)continue;int available=world.Industry.MarketAvailable(Town,good),held=owner.Inventory.Quantity(SettlementIndustry.ItemId(good));
            if(available==0&&held==0)continue;
            GUILayout.BeginHorizontal();GUILayout.Label(good+" | stock "+available+" | carried "+held,GUILayout.Width(265));
            GUI.enabled=available>0&&owner.Inventory.Gold>=world.Industry.Quote(Town,good,true);
            if(GUILayout.Button("Buy "+world.Industry.Quote(Town,good,true),GUILayout.Width(100)))Trade(good,true);
            GUI.enabled=held>0&&world.Industry.TreasuryAt(Town)>=world.Industry.Quote(Town,good,false);
            if(GUILayout.Button("Sell "+world.Industry.Quote(Town,good,false),GUILayout.Width(100)))Trade(good,false);
            GUI.enabled=true;GUILayout.EndHorizontal();
        }
        GUILayout.EndScrollView();
    }
    void OnGUI()
    {
        if(!InGame||owner==null||owner.Inventory==null)return;
        float scale=Mathf.Min(Screen.width/960f,Screen.height/540f);if(scale<=0)return;
        var old=GUI.matrix;GUI.matrix=Matrix4x4.TRS(new Vector3((Screen.width-960*scale)/2,(Screen.height-540*scale)/2,0),Quaternion.identity,new Vector3(scale,scale,1));
        try
        {
            if(endpoint!=null)
            {
                GUILayout.BeginArea(new Rect(330,20,615,500),GUI.skin.box);
                GUILayout.Label(target.Sheet.Name+" — "+Role);
                GUILayout.BeginHorizontal();if(GUILayout.Button("Talk"))panel="talk";if(CanTrade&&GUILayout.Button("Trade")){panel="trade";scroll=Vector2.zero;}if(GUILayout.Button("Work / Quests"))panel="quest";if(GUILayout.Button("Leave")){Close();GUILayout.EndHorizontal();GUILayout.EndArea();return;}GUILayout.EndHorizontal();
                if(panel=="trade")MarketPanel();
                else if(panel=="quest"){scroll=GUILayout.BeginScrollView(scroll,GUILayout.Height(305));QuestPanel();GUILayout.EndScrollView();}
                else{
                    GUILayout.Label(reply??"",new GUIStyle(GUI.skin.label){wordWrap=true,fontSize=18});
                    message=GUILayout.TextField(message??"",300);
                    if(GUILayout.Button("Say")&&message.Length>0){var words=message;message="";Say(words);}
                    GUILayout.BeginHorizontal();if(GUILayout.Button("Your work?"))Say("What work do you do?");if(GUILayout.Button("Your home?"))Say("Where is your home?");if(GUILayout.Button("Remember me?"))Say("Do you remember me?");GUILayout.EndHorizontal();
                }
                GUILayout.Label(notice,new GUIStyle(GUI.skin.label){wordWrap=true});GUILayout.EndArea();
            }
            else
            {
                GUILayout.BeginArea(new Rect(330,400,615,130),GUI.skin.box);
                GUILayout.Label(TargetInRange(12)?target.Sheet.Name+"  "+Mathf.RoundToInt(target.GetComponent<Combatant>().Health)+" HP":"No selected character");
                GUILayout.BeginHorizontal();if(GUILayout.Button("Talk [E]"))Talk();if(GUILayout.Button("Target [Tab]"))target=Nearest(12);if(GUILayout.Button("Light [F]"))Attack(false);if(GUILayout.Button("Heavy [G]"))Attack(true);GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal();if(GUILayout.Button("Block [B]"))Defend(Defence.Block);if(GUILayout.Button("Parry [R]"))Defend(Defence.Parry);if(GUILayout.Button("Dodge [Alt]"))Dodge();GUILayout.EndHorizontal();GUILayout.Label(notice);
                GUILayout.EndArea();
                if(Application.isMobilePlatform)
                {
                    GUILayout.BeginArea(new Rect(15,300,260,230),GUI.skin.box);Vector2 movement=Vector2.zero;
                    GUILayout.BeginHorizontal();GUILayout.Space(75);if(GUILayout.RepeatButton("▲",GUILayout.Width(75),GUILayout.Height(55)))movement.y=1;GUILayout.EndHorizontal();
                    GUILayout.BeginHorizontal();if(GUILayout.RepeatButton("◀",GUILayout.Width(75),GUILayout.Height(55)))movement.x=-1;if(GUILayout.RepeatButton("▼",GUILayout.Width(75),GUILayout.Height(55)))movement.y=-1;if(GUILayout.RepeatButton("▶",GUILayout.Width(75),GUILayout.Height(55)))movement.x=1;GUILayout.EndHorizontal();
                    if(GUILayout.Button("Jump",GUILayout.Height(40)))input.Jump();if(Event.current.type==EventType.Repaint)input.SetTouchMove(movement);GUILayout.EndArea();
                }
            }
        }finally{GUI.matrix=old;}
    }
    void OnDisable(){Close();if(input!=null)input.SetTouchMove(Vector2.zero);}
    void OnDestroy()
    {
        if(actor!=null)actor.DamageReceived-=Hit;dialogueHttp.Dispose();
        if(light!=null)Destroy(light);if(heavy!=null)Destroy(heavy);if(unarmed!=null)Destroy(unarmed);
        foreach(var d in runtimeItems)if(d!=null)Destroy(d);if(runtimeCatalogue!=null)Destroy(runtimeCatalogue);
    }
}
