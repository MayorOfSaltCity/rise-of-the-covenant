using UnityEngine;
using Covenant.Core;
using Covenant.Quests;
using Covenant.Inventory;
using Covenant.Integration;
using Covenant.Characters.Actions;

public sealed class OpeningQuest : MonoBehaviour
{
 const string Id="Q001", Giver="CH002", Town="C01 Ember hearth-clans/Hearthspire (Ember city)";
 Transform gate,office,clerk;
 QuestJournal journal;
 QuestDefinition definition;
 string choice;
 float next;
 public void Configure(Transform world,Transform municipalClerk)
 {
  gate=world==null?null:world.Find(Town+"/City gates");
  office=world==null?null:world.Find(Town+"/Records office");
  clerk=municipalClerk;
  if(gate==null||office==null||clerk==null){Debug.LogError("Q001 missing authored landmark or CH002");return;}
  journal=QuestJournal.Instance;
  if(journal==null)journal=FindFirstObjectByType<QuestJournal>();
  if(journal==null)journal=gameObject.AddComponent<QuestJournal>();
  definition=ScriptableObject.CreateInstance<QuestDefinition>();
  definition.Id=Id;definition.GiverId=Giver;definition.Title="The Red Horizon";
  definition.Description="Observe the horizon, speak to Marek Flint and reach the records office.";
  definition.Objectives=new[]{new QuestObjective{Id="Q001.O01",Target="Q001.crimson_dawn",Kind=ObjectiveKind.Interact},new QuestObjective{Id="Q001.O02",Target="Q001.municipal_clerk",Kind=ObjectiveKind.Talk},new QuestObjective{Id="Q001.O03",Target="Q001.records_office",Kind=ObjectiveKind.Visit}};
  definition.Outcomes=new[]{new QuestOutcome{Id="investigate",SetFlags=new[]{"dawn_witnessed","Q001.choice.investigate"}},new QuestOutcome{Id="help",SetFlags=new[]{"dawn_witnessed","Q001.choice.help"}}};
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
  if(journal.Status(Id)==QuestStatus.Active&&journal.ObjectiveDone(Id,1)&&Near(office,6))
   journal.Report("Q001:office",ObjectiveKind.Visit,"Q001.records_office");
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
  string hint=!observed?"City gates — observe the horizon":!talked?"Speak to Marek Flint":"Records office";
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
  if(state==QuestStatus.Ready&&Near(office,6)&&GUILayout.Button("Finish at the records office"))
  {
   var inventory=GetComponent<InventoryOwner>()?.Inventory;
   journal.Complete(Id,Giver,journal.HasFlag("Q001.selected.help")?"help":"investigate",inventory);
  }
  GUILayout.EndArea();
 }
}
