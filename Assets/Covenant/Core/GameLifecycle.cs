using UnityEngine;
namespace Covenant.Core {
 [DisallowMultipleComponent]
 public sealed class GameLifecycle:MonoBehaviour {
  public static GameLifecycle Instance {get;private set;}
  public GameModes Modes {get;private set;}=new GameModes();
  float resumeScale=1f;
  bool Frozen(GameMode mode)=>mode==GameMode.Boot||mode==GameMode.MainMenu||mode==GameMode.Loading||mode==GameMode.Pause||mode==GameMode.Death;
  [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
  static void ResetStatics(){Instance=null;}
  [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
  static void Bootstrap(){if(Instance==null)new GameObject("GameLifecycle").AddComponent<GameLifecycle>();}
  void Awake(){if(Instance!=null&&Instance!=this){Destroy(gameObject);return;}Instance=this;DontDestroyOnLoad(gameObject);resumeScale=Time.timeScale>0?Time.timeScale:1;Time.timeScale=0;}
  public bool Enter(GameMode next){
   var wasPaused=Frozen(Modes.Current);
   if(!Modes.TryEnter(next))return false;
   if(!wasPaused&&Frozen(Modes.Current)){resumeScale=Time.timeScale;Time.timeScale=0;}
   else if(wasPaused&&!Frozen(Modes.Current))Time.timeScale=resumeScale;
   return true;
  }
  public bool CompleteBoot()=>Modes.Current==GameMode.Boot&&Enter(GameMode.MainMenu);
  public bool Resume()=>Modes.IsPaused&&Enter(Modes.Previous);
  void OnDestroy(){if(Instance!=this)return;if(Modes.IsPaused)Time.timeScale=resumeScale;Instance=null;}
 }
}