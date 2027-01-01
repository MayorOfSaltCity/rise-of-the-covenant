using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using Covenant.Core;
using Covenant.Inventory;
using Covenant.Quests;
using Covenant.Persistence;
namespace Covenant.UI {
 public sealed class RuntimeRpgMenus:MonoBehaviour {
 GameMenu menu; WorldLoadCoordinator loader; WorldSaveService save;
 string slot="manual",status="",filter="Active",tracked; Vector2 scroll;
 float bootUntil; GUIStyle heading,body; string scene;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
 readonly WorldDeveloperPanel developerPanel=new WorldDeveloperPanel();
 bool developerOpen, developerResume;
 void OpenDeveloperPanel(){
  if(menu.Mode!=GameMode.Pause){
   if(!GameLifecycle.Instance.Modes.AcceptsMovement||PlayerInteractionState.PanelOpen)return;
   menu.Pause();
   if(menu.Mode!=GameMode.Pause)return;
   developerResume=true;
  }else developerResume=false;
  developerPanel.Open();
  developerOpen=true;
 }
 void CloseDeveloperPanel(){
  developerOpen=false;
  if(developerResume&&menu.Mode==GameMode.Pause)menu.Resume();
  developerResume=false;
 }
#endif
 [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
 static void Install(){var life=GameLifecycle.Instance;if(life!=null&&life.GetComponent<RuntimeRpgMenus>()==null)life.gameObject.AddComponent<RuntimeRpgMenus>();}
 void Start(){menu=GetComponent<GameMenu>();if(menu==null)menu=gameObject.AddComponent<GameMenu>();loader=GetComponent<WorldLoadCoordinator>();if(loader==null)loader=gameObject.AddComponent<WorldLoadCoordinator>();save=WorldSaveService.Instance;if(save==null)save=new GameObject("World Save Service").AddComponent<WorldSaveService>();scene=SceneManager.GetActiveScene().path;menu.ConfigureNewGameScene(scene);bootUntil=Time.unscaledTime;}
 void Update(){if(menu==null)return;var life=GameLifecycle.Instance;if(life.Modes.Current==GameMode.Boot)return;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
 if(developerOpen&&menu.Mode!=GameMode.Pause){developerOpen=false;developerResume=false;}
 if(developerOpen){
  if(Input.GetKeyDown(KeyCode.F8)||Input.GetKeyDown(KeyCode.Escape))CloseDeveloperPanel();
  return;
 }
 if(Input.GetKeyDown(KeyCode.F8)){OpenDeveloperPanel();return;}
#endif
 if(PlayerInteractionState.PanelOpen)return;
 if(Input.GetKeyDown(KeyCode.Escape)){if(life.Modes.AcceptsMovement)menu.Pause();else if(menu.Mode==GameMode.Pause){if(menu.Page==MenuPage.Pause)menu.Resume();else menu.Back();}}
 if(Input.GetKeyDown(KeyCode.I))Open(MenuPage.Inventory);if(Input.GetKeyDown(KeyCode.J))Open(MenuPage.Journal);}
 void Open(MenuPage page){if(GameLifecycle.Instance.Modes.AcceptsMovement)menu.Pause();if(menu.Mode==GameMode.Pause){menu.Open(page);scroll=Vector2.zero;}}
 InventoryOwner Player(){foreach(var o in FindObjectsByType<InventoryOwner>(FindObjectsSortMode.None))if(o.CompareTag("Player")||o.GetComponentInParent<Camera>()!=null||o.SaveKey=="inventory:CH001")return o;return null;}
 void Button(string label,Action action){if(GUILayout.Button(label,GUILayout.MinHeight(42)))action();}
 void OnGUI(){if(menu==null)return;var mode=menu.Mode;if(mode==GameMode.Boot)return;var scale=Mathf.Min(Screen.width/960f,Screen.height/540f);if(scale<=0)return;var old=GUI.matrix;GUI.matrix=Matrix4x4.TRS(new Vector3((Screen.width-960*scale)/2,(Screen.height-540*scale)/2,0),Quaternion.identity,new Vector3(scale,scale,1));
#if UNITY_EDITOR || DEVELOPMENT_BUILD
 if(developerOpen&&mode==GameMode.Pause){
  GUILayout.BeginArea(new Rect(20,24,420,492),GUI.skin.box);
  developerPanel.Draw();
  Button(developerResume?"Close and resume":"Back",CloseDeveloperPanel);
  GUILayout.EndArea();
  GUI.matrix=old;
  return;
 }
#endif
 heading=new GUIStyle(GUI.skin.label){fontSize=26,wordWrap=true};body=new GUIStyle(GUI.skin.label){fontSize=16,wordWrap=true};
 if(GameLifecycle.Instance.Modes.AcceptsMovement){GUILayout.BeginArea(new Rect(12,12,300,110),GUI.skin.box);GUILayout.BeginHorizontal();Button("Pause",menu.Pause);Button("Inventory",()=>Open(MenuPage.Inventory));Button("Quests",()=>Open(MenuPage.Journal));GUILayout.EndHorizontal();var j=QuestJournal.Instance;if(j!=null)foreach(var q in j.Entries())if(q.Id==tracked){GUILayout.Label(q.Title+"  "+q.Completed+"/"+q.Total,body);break;}GUILayout.EndArea();}
 else if(mode==GameMode.Boot||mode==GameMode.Loading||mode==GameMode.MainMenu||mode==GameMode.Pause){if(mode!=GameMode.MainMenu)GUI.Box(new Rect(0,0,960,540),"");GUILayout.BeginArea(mode==GameMode.MainMenu?new Rect(36,60,350,450):new Rect(80,24,800,492),mode==GameMode.MainMenu?GUIStyle.none:GUI.skin.box);GUILayout.Label("RISE OF THE COVENANT",heading);
 if(mode==GameMode.Boot)GUILayout.Label("Initialising world...");
 else if(mode==GameMode.Loading)GUILayout.Label("Loading "+Mathf.RoundToInt((loader.Busy?loader.Progress:menu.LoadingProgress)*100)+"%");
 else {GUILayout.Label(menu.Page.ToString(),heading);scroll=GUILayout.BeginScrollView(scroll);
 switch(menu.Page){
 case MenuPage.Main: if(save.Exists("autosave"))Button("Continue",()=>Load("autosave"));Button("New Game",()=>{if(!menu.NewGame())status="Gameplay scene unavailable";});Button("Load Game",()=>menu.Open(MenuPage.Load));Button("Settings",()=>menu.Open(MenuPage.Settings));Button("Exit",menu.Exit);break;
 case MenuPage.Pause:Button("Resume",menu.Resume);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
 Button("Developer panel (F8)",OpenDeveloperPanel);
#endif
 Button("Inventory",()=>Open(MenuPage.Inventory));Button("Quest Journal",()=>Open(MenuPage.Journal));Button("Save Game",()=>menu.Open(MenuPage.Save));Button("Load Game",()=>menu.Open(MenuPage.Load));Button("Settings",()=>menu.Open(MenuPage.Settings));Button("Return to Main Menu",menu.MainMenu);break;
 case MenuPage.Inventory:Inventory();break;
 case MenuPage.Journal:Journal();break;
 case MenuPage.Save:slot=GUILayout.TextField(slot);Button("Save",()=>status=save.Save(slot)?"Saved":save.Error);break;
 case MenuPage.Load:foreach(var name in save.Slots()){var selected=name;Button(selected,()=>Load(selected));}break;
 case MenuPage.Settings:GUILayout.Label("Volume");float v=GUILayout.HorizontalSlider(menu.Settings.Volume,0,1);if(v!=menu.Settings.Volume)menu.Settings.Set(v,menu.Settings.Quality,menu.Settings.FrameRate);Button("30 FPS",()=>menu.Settings.Set(v,menu.Settings.Quality,30));Button("60 FPS",()=>menu.Settings.Set(v,menu.Settings.Quality,60));break;
 }GUILayout.EndScrollView();if(menu.Page!=MenuPage.Main&&menu.Page!=MenuPage.Pause)Button("Back",menu.Back);GUILayout.Label(status??loader.Error??"",body);}
 GUILayout.EndArea();}GUI.matrix=old;}
 void Load(string name){if(!loader.Begin(name))status=loader.Error??"Unable to load";}
 void Inventory(){var owner=Player();if(owner==null||owner.Inventory==null){GUILayout.Label("Player inventory unavailable");return;}var equipment=owner.GetComponent<InventoryEquipment>();var consumable=owner.GetComponent<InventoryConsumable>();GUILayout.Label("Gold: "+owner.Inventory.Gold+"   Weight: "+owner.Inventory.Weight.ToString("0.0"),body);foreach(var stack in owner.Inventory.Capture().Stacks){var item=owner.Catalogue.Find(stack.ItemId);if(item==null)continue;GUILayout.BeginVertical(GUI.skin.box);GUILayout.Label(item.DisplayName+" × "+stack.Quantity,body);GUILayout.Label(item.Description??"",body);if(equipment!=null&&(item.Kind==ItemKind.Weapon||item.Kind==ItemKind.Armour))Button("Equip",()=>status=equipment.Equip(item.Id)?"Equipped":"Cannot equip");if(consumable!=null&&item.Kind==ItemKind.Consumable)Button("Use",()=>status=consumable.Use(item.Id)?"Used":"Cannot use");GUILayout.EndVertical();}if(equipment!=null)foreach(EquipmentSlot s in Enum.GetValues(typeof(EquipmentSlot))){var item=equipment.Get(s);if(item!=null)Button("Unequip "+s+": "+item.DisplayName,()=>equipment.Unequip(s));}}
 void Journal(){GUILayout.BeginHorizontal();foreach(var f in new[]{"Active","Completed","Failed","Expired"})Button(f,()=>filter=f);GUILayout.EndHorizontal();var journal=QuestJournal.Instance;if(journal==null){GUILayout.Label("Quest journal unavailable");return;}foreach(var q in journal.Entries()){bool show=filter=="Active"?(q.Status==QuestStatus.Active||q.Status==QuestStatus.Ready):filter=="Expired"?q.Reason=="expired":filter=="Failed"?q.Status==QuestStatus.Failed&&q.Reason!="expired":q.Status==QuestStatus.Completed;if(!show)continue;GUILayout.BeginVertical(GUI.skin.box);GUILayout.Label(q.Title+" — "+q.Status,heading);GUILayout.Label("Giver: "+q.Giver+"   Progress: "+q.Completed+"/"+q.Total,body);foreach(var objective in q.Objectives)GUILayout.Label(objective,body);if(q.Remaining>=0)GUILayout.Label("Remaining world time: "+TimeSpan.FromSeconds(q.Remaining).ToString(),body);if(!string.IsNullOrEmpty(q.Outcome))GUILayout.Label("Outcome: "+q.Outcome,body);if(q.Status==QuestStatus.Active||q.Status==QuestStatus.Ready)Button(tracked==q.Id?"Untrack":"Track quest",()=>tracked=tracked==q.Id?null:q.Id);GUILayout.EndVertical();}}
 }
}