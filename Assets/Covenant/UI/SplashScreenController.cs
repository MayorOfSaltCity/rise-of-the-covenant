using UnityEngine;
using Covenant.Core;
namespace Covenant.UI {
 public sealed class SplashScreenController:MonoBehaviour {
 [System.Serializable] public sealed class Splash {public string Name,Detail;public Texture2D Logo;public float Duration=2.5f;public bool Mandatory;}
 [SerializeField] Splash[] entries;
 int index;float started;
 [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
 static void Install(){var life=GameLifecycle.Instance;if(life!=null&&life.GetComponent<SplashScreenController>()==null)life.gameObject.AddComponent<SplashScreenController>();}
 void Awake(){if(entries==null||entries.Length==0)entries=new[]{new Splash{Name="Unity",Detail="Game engine",Mandatory=true},new Splash{Name="UMA",Detail="Character generation"},new Splash{Name="Kevin Iglesias",Detail="Human melee and archer animations"},new Splash{Name="EEJANAI",Detail="Unarmed combat animations"},new Splash{Name="RISE OF THE COVENANT",Detail="A living world",Duration=3}};started=Time.unscaledTime;}
 void Update(){var life=GameLifecycle.Instance;if(life==null||life.Modes.Current!=GameMode.Boot)return;var e=entries[index];float elapsed=Time.unscaledTime-started;if(elapsed>=Mathf.Max(1,e.Duration)||(!e.Mandatory&&elapsed>.5f&&(Input.GetKeyDown(KeyCode.Space)||Input.GetKeyDown(KeyCode.Escape)))){index++;started=Time.unscaledTime;if(index>=entries.Length){index=entries.Length-1;life.CompleteBoot();}}}
 void OnGUI(){if(GameLifecycle.Instance==null||GameLifecycle.Instance.Modes.Current!=GameMode.Boot)return;var e=entries[index];GUI.depth=-100;var old=GUI.color;GUI.color=Color.black;GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.whiteTexture);float t=Time.unscaledTime-started;float a=Mathf.Clamp01(Mathf.Min(t/.45f,(e.Duration-t)/.45f));GUI.color=new Color(1,1,1,a);var title=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontSize=Mathf.Max(20,Screen.height/14)};var detail=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontSize=Mathf.Max(12,Screen.height/32)};if(e.Logo!=null)GUI.DrawTexture(new Rect(Screen.width*.3f,Screen.height*.18f,Screen.width*.4f,Screen.height*.45f),e.Logo,ScaleMode.ScaleToFit);else GUI.Label(new Rect(0,Screen.height*.3f,Screen.width,Screen.height*.25f),e.Name,title);GUI.Label(new Rect(0,Screen.height*.65f,Screen.width,Screen.height*.1f),e.Detail,detail);GUI.color=old;}
 }
}