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
  public MenuPage Page=>navigation.Current;
  public GameMode Mode=>GameLifecycle.Instance.Modes.Current;
  public GameSettings Settings=>settings;
  public float LoadingProgress=>loader.Progress;
  public string LoadingError=>loader.Error;
  public bool CanStart=>!string.IsNullOrWhiteSpace(newGameScene)&&Application.CanStreamedLevelBeLoaded(newGameScene);
  [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
  static void Install(){var life=GameLifecycle.Instance;if(life!=null&&life.GetComponent<GameMenu>()==null)life.gameObject.AddComponent<GameMenu>();}
  void Awake(){loader=GetComponent<SceneLoading>();if(loader==null)loader=gameObject.AddComponent<SceneLoading>();settings.Load();}
  void Update(){var mode=Mode;if(mode!=observed){navigation.Reset(mode);observed=mode;}}
  public void ConfigureNewGameScene(string scene){newGameScene=scene;}
  public bool NewGame()=>Mode==GameMode.MainMenu&&CanStart&&loader.Begin(newGameScene);
  public bool Open(MenuPage page)=>(Mode==GameMode.MainMenu||Mode==GameMode.Pause)&&navigation.Open(page);
  public void Back()=>navigation.Back();
  public void Pause()=>GameLifecycle.Instance.Enter(GameMode.Pause);
  public void Resume()=>GameLifecycle.Instance.Resume();
  public void MainMenu(){if(Mode==GameMode.Pause)GameLifecycle.Instance.Enter(GameMode.MainMenu);}
  public void Exit(){if(Mode==GameMode.MainMenu)Application.Quit();}
 }
}