using UnityEngine;
using UnityEngine.UIElements;
using Covenant.Core;
namespace Covenant.UI {
 [RequireComponent(typeof(UIDocument))]
 public sealed class CovenantSceneEntry : MonoBehaviour {
  void Start(){if(GameLifecycle.Instance!=null)GameLifecycle.Instance.CompleteBoot();}
  void Update(){
   var life=GameLifecycle.Instance;
   if(life==null)return;
   if(life.Modes.Current==GameMode.Exploration && Input.GetKeyDown(KeyCode.Escape))life.Enter(GameMode.Pause);
  }
 }
}