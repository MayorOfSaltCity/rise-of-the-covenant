using UnityEngine;
namespace Covenant.Core {
 [DisallowMultipleComponent]
 public sealed class GameLifecycle:MonoBehaviour {
  public static GameLifecycle Instance {get;private set;}
  public GameModes Modes {get;private set;}=new GameModes();
  float resumeScale=1f;
  [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
  static void ResetStatics(){Instance=null;}
  [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
  static void Bootstrap(){if(Instance==null)new GameObject("GameLifecycle").AddComponent<GameLifecycle>();}
  void Awake(){if(Instance!=null&&Instance!=this){Destroy(gameObject);return;}Instance=this;DontDestroyOnLoad(gameObject);}
  public bool Enter(GameMode next){
   var wasPaused=Modes.IsPaused;
   if(!Modes.TryEnter(next))return false;
   if(!wasPaused&&Modes.IsPaused){resumeScale=Time.timeScale;Time.timeScale=0;}
   else if(wasPaused&&!Modes.IsPaused)Time.timeScale=resumeScale;
   return true;
  }
  public bool CompleteBoot()=>Modes.Current==GameMode.Boot&&Enter(GameMode.MainMenu);
  public bool Resume()=>Modes.IsPaused&&Enter(Modes.Previous);
  void OnDestroy(){if(Instance!=this)return;if(Modes.IsPaused)Time.timeScale=resumeScale;Instance=null;}
 }
}