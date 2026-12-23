using UnityEngine;
using System.Linq;
using Covenant.WorldMemory;
using Covenant.Core;
using Covenant.Quests;
using Covenant.Inventory;
using Covenant.Integration;
using Covenant.Characters.Actions;

public sealed class OpeningQuest : MonoBehaviour
{
 const string Id="Q001", Giver="CH002", Town="C01 Ember hearth-clans/Hearthspire (Ember city)";
 Transform gate,office,clerk,shelter;
 PopulationMember[] residents;
 PopulationStreamer streamer;
 NpcWorldHost host;
 double Now=>QuestWorldClock.SimulationTimestamp.ToUnixTimeSeconds();
 bool Helping=>journal.HasFlag("Q001.selected.help")&&!journal.HasFlag("Q001.aid.completed")&&!journal.HasFlag("Q001.aid.abandoned");
 QuestJournal journal;
 QuestDefinition definition;
 string choice;
 float next;
 public void Configure(Transform world,Transform municipalClerk,PopulationMember[] people,PopulationStreamer owner,NpcWorldHost mind)
 {
  gate=world==null?null:world.Find(Town+"/City gates");
  office=world==null?null:world.Find(Town+"/Records office");
  clerk=municipalClerk;residents=people;streamer=owner;host=mind;
  shelter=world==null?null:world.Find(Town+"/Temple of the First Flame");
  if(gate==null||office==null||clerk==null){Debug.LogError("Q001 missing authored landmark or CH002");return;}
  journal=QuestJournal.Instance;
  if(journal==null)journal=FindFirstObjectByType<QuestJournal>();
  if(journal==null)journal=gameObject.AddComponent<QuestJournal>();
  definition=ScriptableObject.CreateInstance<QuestDefinition>();
  definition.Id=Id;definition.GiverId=Giver;definition.Title="The Red Horizon";
  definition.Description="Observe the horizon, speak to Marek Flint and reach the records office.";
  definition.Objectives=new[]{new QuestObjective{Id="Q001.O01",Target="Q001.crimson_dawn",Kind=ObjectiveKind.Interact},new QuestObjective{Id="Q001.O02",Target="Q001.municipal_clerk",Kind=ObjectiveKind.Talk},new QuestObjective{Id="Q001.O03",Target="Q001.records_office",Kind=ObjectiveKind.Visit}};
  definition.Outcomes=new[]{new QuestOutcome{Id="investigate",SetFlags=new[]{"dawn_witnessed","Q001.choice.investigate"}},new QuestOutcome{Id="help",RequiredFlags=new[]{"Q001.aid.completed"},SetFlags=new[]{"dawn_witnessed","Q001.choice.help"}}};
  definition.ContinuationQuestId="Q002";
  journal.RegisterDefinition(definition);
  var clock=FindFirstObjectByType<QuestWorldClock>();
  if(clock!=null)journal.BindClock(clock);
 }
 bool Playing=>GameLifecycle.Instance!=null&&GameLifecycle.Instance.Modes.AcceptsMovement;
 bool Near(Transform target,float distance)=>target!=null&&Vector3.Distance(transform.position,target.position)<=distance;
 void Update()
 {
  if(journal==null||gate==null||!Playing||Time.unscaledTime<next)return;
  next=Time.unscaledTime+.15f;
  if(journal.IsAvailable(Id)&&Near(gate,80))journal.Accept(Id,Giver);
  TickResidents();
  if(journal.Status(Id)==QuestStatus.Active&&journal.ObjectiveDone(Id,1)&&!Helping&&Near(office,6))
   journal.Report("Q001:office",ObjectiveKind.Visit,"Q001.records_office");
 }
 bool Eligible(PopulationMember m)=>m!=null&&m.Sheet!=null&&m.Sheet.Settlement==Town&&m.Id!="CH001"&&m.Id!=Giver&&!streamer.Roster.IsDead(m.Id)&&!streamer.Roster.IsServing(m.Id);
 bool Frightened(PopulationMember m)
 {
  var npc=m.GetComponent<NpcIdentity>();var will=streamer.FreeWill.Get(m.Id);
  return npc!=null&&will!=null&&will.Action!=FreeWillController.Intent.Fight&&(npc.Emotion.Fear>.35f||will.Courage<.55f);
 }
 void TickResidents()
 {
  if(shelter==null||streamer?.Roster==null||host==null||residents==null||journal.Status(Id)==null||journal.IsResolved(Id))return;
  foreach(var m in residents)
  {
   if(!Eligible(m)||!m.gameObject.activeInHierarchy)continue;
   var life=m.GetComponent<PopulationLife>();if(life==null)continue;
   string offered="Q001.aid.offered."+m.Id;
   if(journal.HasFlag(offered)&&!journal.HasFlag("Q001.aid.receipt."+m.Id)&&life.AtShelter&&Near(m.transform,8))
   {
    if(journal.MarkOpeningAid(m.Id))
    {
     streamer.Conversations.Remember(host.World,m.Id,"CH001",Town,Now,"Reach shelter","Iren accompanied me to shelter",2,"",new[]{"Arrived at temple shelter"});
     streamer.FreeWill.Influence(m.Id,.15f,-.05f);
    }
   }
   if(!life.HasShelterRoute&&!life.AtShelter&&Frightened(m))
   {
    if(journal.HasFlag(offered)||!Helping)life.SeekShelter(shelter,Now+3600);
   }
  }
 }
 public bool CanOfferAid(PopulationMember m)=>journal!=null&&Helping&&Eligible(m)&&Frightened(m)&&Near(m.transform,3)&&!journal.HasFlag("Q001.aid.offered."+m.Id)&&m.GetComponent<PopulationLife>()?.AtShelter!=true;
 public string OfferAid(PopulationMember m)
 {
  if(!CanOfferAid(m))return "No assistance needed.";
  var npc=m.GetComponent<NpcIdentity>();var life=m.GetComponent<PopulationLife>();
  if(npc.Personality.SelfPreservation<.3f||life==null||!life.SeekShelter(shelter,Now+3600))return "I will find my own way.";
  journal.MarkOpeningOffer(m.Id);return "Thank you. Walk with me to the temple.";
 }
 public bool CanDiscuss(string npc)=>journal!=null&&npc==Giver&&journal.Status(Id)==QuestStatus.Active&&journal.ObjectiveDone(Id,0)&&!journal.ObjectiveDone(Id,1)&&Near(clerk,3);
 public bool Discuss(string npc,string decision)
 {
  if(!CanDiscuss(npc)||(decision!="help"&&decision!="investigate"))return false;
  choice=decision;journal.SetOpeningChoice(decision);
  return journal.Report("Q001:clerk",ObjectiveKind.Talk,"Q001.municipal_clerk");
 }
 void OnGUI()
 {
  if(!Playing||journal==null||gate==null||PlayerInteractionState.PanelOpen)return;
  var state=journal.Status(Id);
  if(state==QuestStatus.Completed||state==QuestStatus.Failed)return;
  bool observed=journal.ObjectiveDone(Id,0),talked=journal.ObjectiveDone(Id,1);
  Transform target=!observed?gate:!talked?clerk:office;
  if(Helping){var resident=residents.Where(m=>Eligible(m)&&m.gameObject.activeInHierarchy&&(CanOfferAid(m)||journal.HasFlag("Q001.aid.offered."+m.Id)&&!journal.HasFlag("Q001.aid.receipt."+m.Id))).OrderBy(m=>(m.transform.position-transform.position).sqrMagnitude).FirstOrDefault();target=resident==null?shelter:resident.transform;}
  string hint=!observed?"City gates — observe the horizon":!talked?"Speak to Marek Flint":"Records office";
  if(Helping)hint="Assist a frightened resident and accompany them to shelter";
  if(state==QuestStatus.Ready)hint="The Red Horizon — resolve";
  var camera=Camera.main;
  if(camera!=null&&target!=null&&state!=QuestStatus.Ready)
  {
   var delta=target.position-transform.position;delta.y=0;
   var right=Vector3.ProjectOnPlane(camera.transform.right,Vector3.up).normalized;
   var forward=Vector3.Cross(right,Vector3.up);
   float angle=Mathf.Atan2(Vector3.Dot(delta,right),Vector3.Dot(delta,forward))*Mathf.Rad2Deg;
   var old=GUI.matrix;var pivot=new Vector2(Screen.width*.5f,65);
   GUIUtility.RotateAroundPivot(angle,pivot);GUI.Label(new Rect(pivot.x-15,pivot.y-15,30,30),"▲",new GUIStyle(GUI.skin.label){fontSize=26,alignment=TextAnchor.MiddleCenter});GUI.matrix=old;
  }
  GUILayout.BeginArea(new Rect(Screen.width*.5f-180,85,360,100),GUI.skin.box);
  GUILayout.Label(hint+(target==null?"":" — "+Mathf.RoundToInt(Vector3.Distance(transform.position,target.position))+" m"));
  if(state==QuestStatus.Active&&!observed&&Near(gate,8)&&GUILayout.Button("Observe the horizon"))
   journal.Report("Q001:dawn",ObjectiveKind.Interact,"Q001.crimson_dawn");
  if(Helping&&GUILayout.Button("Continue without helping"))journal.AbandonOpeningAid();
  if(state==QuestStatus.Ready&&Near(office,6)&&GUILayout.Button("Finish at the records office"))
  {
   var inventory=GetComponent<InventoryOwner>()?.Inventory;
   journal.Complete(Id,Giver,journal.HasFlag("Q001.aid.completed")?"help":"investigate",inventory);
  }
  GUILayout.EndArea();
 }
}
