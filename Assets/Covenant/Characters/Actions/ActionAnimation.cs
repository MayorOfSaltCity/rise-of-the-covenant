using UnityEngine;
namespace Covenant.Characters.Actions {
 [RequireComponent(typeof(Animator))]
 public sealed class ActionAnimation:MonoBehaviour {
  [SerializeField] CharacterActions actions;
  [SerializeField] string postureParameter="Posture",bodyParameter="BodyAction",speechParameter="SpeechAction";
  Animator animator;int posture,body,speech;
  void Awake(){animator=GetComponent<Animator>();posture=Animator.StringToHash(postureParameter);body=Animator.StringToHash(bodyParameter);speech=Animator.StringToHash(speechParameter);}
  void Update(){if(actions==null)return;animator.SetInteger(posture,(int)actions.State.Posture);animator.SetInteger(body,(int)actions.State.Body);animator.SetInteger(speech,(int)actions.State.Speech);}
 }
}