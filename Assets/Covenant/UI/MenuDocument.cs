using UnityEngine;
using UnityEngine.UIElements;
using Covenant.Core;
namespace Covenant.UI {
 [RequireComponent(typeof(UIDocument))]
 public sealed class MenuDocument:MonoBehaviour {
  [SerializeField] string newGameScene;
  UIDocument document; VisualElement root;
  GameMenu menu;
  void OnEnable(){document=GetComponent<UIDocument>();}
  void Update(){
   if(menu==null&&GameLifecycle.Instance!=null)menu=GameLifecycle.Instance.GetComponent<GameMenu>();
   if(menu==null)return;
   if(GameLifecycle.Instance.GetComponent<RuntimeRpgMenus>()!=null){document.rootVisualElement.style.display=DisplayStyle.None;return;}
   if(root!=document.rootVisualElement){root=document.rootVisualElement;Bind();}
   if(root==null)return;
   var mode=menu.Mode;
   root.style.display=mode==GameMode.Boot||mode==GameMode.MainMenu||mode==GameMode.Pause||mode==GameMode.Loading?DisplayStyle.Flex:DisplayStyle.None;
   Show("boot",mode==GameMode.Boot);Show("loading",mode==GameMode.Loading);
   foreach(MenuPage page in System.Enum.GetValues(typeof(MenuPage)))Show("page-"+page.ToString().ToLowerInvariant(),(mode==GameMode.MainMenu||mode==GameMode.Pause)&&menu.Page==page);
   var progress=root.Q<ProgressBar>("loading-progress");if(progress!=null){progress.lowValue=0;progress.highValue=100;progress.value=menu.LoadingProgress*100;}
   var error=root.Q<Label>("loading-error");if(error!=null)error.text=menu.LoadingError??"";
   root.Q<Button>("new-game")?.SetEnabled(menu.CanStart);
   ApplySafeArea();
  }
  void Bind(){
   if(root==null)return;
   if(!string.IsNullOrWhiteSpace(newGameScene))menu.ConfigureNewGameScene(newGameScene);
   Button("new-game",()=>menu.NewGame());Button("resume",menu.Resume);Button("back",menu.Back);Button("main-menu",menu.MainMenu);Button("exit",menu.Exit);
   foreach(MenuPage page in System.Enum.GetValues(typeof(MenuPage))){var target=page;Button("open-"+page.ToString().ToLowerInvariant(),()=>menu.Open(target));}
   var volume=root.Q<Slider>("volume");if(volume!=null){volume.SetValueWithoutNotify(menu.Settings.Volume);volume.RegisterValueChangedCallback(e=>menu.Settings.Set(e.newValue,menu.Settings.Quality,menu.Settings.FrameRate));}
   Button("fps-30",()=>menu.Settings.Set(menu.Settings.Volume,menu.Settings.Quality,30));Button("fps-60",()=>menu.Settings.Set(menu.Settings.Volume,menu.Settings.Quality,60));
  }
  void Button(string name,System.Action action){var b=root.Q<Button>(name);if(b!=null)b.clicked+=action;}
  void Show(string name,bool visible){var element=root.Q(name);if(element!=null)element.style.display=visible?DisplayStyle.Flex:DisplayStyle.None;}
  void ApplySafeArea(){
   if(!Application.isMobilePlatform||root.panel==null)return;
   var safe=Screen.safeArea;
   var a=RuntimePanelUtils.ScreenToPanel(root.panel,new Vector2(safe.xMin,Screen.height-safe.yMax));
   var b=RuntimePanelUtils.ScreenToPanel(root.panel,new Vector2(safe.xMax,Screen.height-safe.yMin));
   var end=RuntimePanelUtils.ScreenToPanel(root.panel,new Vector2(Screen.width,Screen.height));
   root.style.paddingLeft=Mathf.Max(0,a.x);root.style.paddingTop=Mathf.Max(0,a.y);root.style.paddingRight=Mathf.Max(0,end.x-b.x);root.style.paddingBottom=Mathf.Max(0,end.y-b.y);
  }
 }
}