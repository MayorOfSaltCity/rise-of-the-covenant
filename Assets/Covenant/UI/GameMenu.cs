using UnityEngine;
using Covenant.Core;
namespace Covenant.UI {
 [DisallowMultipleComponent]
 public sealed class GameMenu:MonoBehaviour {
  [SerializeField] string newGameScene;
  readonly MenuNavigation navigation=new MenuNavigation();
  readonly GameSettings settings=new GameSettings();
  SceneLoading loader;
  GameMode observed=GameMode.Boot;
  public void ConfigureNewGameScene(string scene){newGameScene=scene;}
  [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
  static void Install(){
   var life=GameLifecycle.Instance;if(life==null)return;
   if(life.GetComponent<GameMenu>()==null)life.gameObject.AddComponent<GameMenu>();
  }
  void Awake(){loader=GetComponent<SceneLoading>();if(loader==null)loader=gameObject.AddComponent<SceneLoading>();settings.Load();}
  void Update(){
   var life=GameLifecycle.Instance;if(life==null)return;
   var mode=life.Modes.Current;
   if(mode!=observed){navigation.Reset(mode);observed=mode;}
  }
  public void Pause(){var life=GameLifecycle.Instance;if(life!=null)life.Enter(GameMode.Pause);}
  public void Resume(){var life=GameLifecycle.Instance;if(life!=null)life.Resume();}
  void OnGUI(){
   var life=GameLifecycle.Instance;if(life==null)return;
   var mode=life.Modes.Current;
   if(mode!=GameMode.Boot&&mode!=GameMode.MainMenu&&mode!=GameMode.Pause&&mode!=GameMode.Loading)return;
   float width=Mathf.Min(440,Screen.width-24),height=Mathf.Min(540,Screen.height-24);
   GUILayout.BeginArea(new Rect((Screen.width-width)/2,(Screen.height-height)/2,width,height),GUI.skin.box);
   GUILayout.Label("RISE OF THE COVENANT");
   if(mode==GameMode.Boot)GUILayout.Label("Initialising game services...");
   else if(mode==GameMode.Loading){GUILayout.Label("Loading... "+Mathf.RoundToInt(loader.Progress*100)+"%");}
   else if(navigation.Current==MenuPage.Settings){
    GUILayout.Label("Master volume");float volume=GUILayout.HorizontalSlider(settings.Volume,0,1);
    int quality=settings.Quality;var names=QualitySettings.names;
    if(names.Length>0){GUILayout.Label("Graphics: "+names[quality]);GUILayout.BeginHorizontal();if(GUILayout.Button("-"))quality=Mathf.Max(0,quality-1);if(GUILayout.Button("+"))quality=Mathf.Min(names.Length-1,quality+1);GUILayout.EndHorizontal();}
    bool full=GUILayout.Toggle(settings.Fullscreen,"Fullscreen");
    if(volume!=settings.Volume||quality!=settings.Quality||full!=settings.Fullscreen)settings.Set(volume,quality,full);
    if(GUILayout.Button("Back"))navigation.Back();
   }else if(navigation.Current!=MenuPage.Main&&navigation.Current!=MenuPage.Pause){
    GUILayout.Label(navigation.Current.ToString());
    GUILayout.Label("This system is not yet connected.");
    if(GUILayout.Button("Back"))navigation.Back();
   }else{
    if(mode==GameMode.MainMenu){
     GUI.enabled=!string.IsNullOrWhiteSpace(newGameScene);if(GUILayout.Button("New Game"))loader.Begin(newGameScene);GUI.enabled=true;
     if(GUILayout.Button("Load Game"))navigation.Open(MenuPage.Load);
     if(GUILayout.Button("Credits"))navigation.Open(MenuPage.Credits);
     if(GUILayout.Button("Exit"))Application.Quit();
    }else{
     if(GUILayout.Button("Resume"))Resume();
     foreach(var page in new[]{MenuPage.Save,MenuPage.Load,MenuPage.Inventory,MenuPage.Character,MenuPage.Journal,MenuPage.Map})if(GUILayout.Button(page.ToString()))navigation.Open(page);
     if(GUILayout.Button("Main Menu"))life.Enter(GameMode.MainMenu);
    }
    if(GUILayout.Button("Settings"))navigation.Open(MenuPage.Settings);
   }
   if(!string.IsNullOrEmpty(loader.Error))GUILayout.Label(loader.Error);
   GUILayout.EndArea();
  }
 }
}