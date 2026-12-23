using UnityEngine;
using UnityEngine.UIElements;
using Covenant.Core;
namespace Covenant.UI {
 [RequireComponent(typeof(UIDocument))]
 public sealed class CovenantSceneEntry : MonoBehaviour {
  void Start(){}
  void Update(){
   var life=GameLifecycle.Instance;
   if(life==null||life.GetComponent<RuntimeRpgMenus>()!=null)return;
   if(life.Modes.Current==GameMode.Exploration && Input.GetKeyDown(KeyCode.Escape))life.Enter(GameMode.Pause);
  }
 }
}