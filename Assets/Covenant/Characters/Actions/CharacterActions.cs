using UnityEngine;
namespace Covenant.Characters.Actions {
 public sealed class CharacterActions:MonoBehaviour {
  [SerializeField] PhysicalCondition condition=new PhysicalCondition();
  [SerializeField,Min(0)] float interactionRange=2.5f;
  [SerializeField,Min(0)] float hungerPerSecond=.01f,thirstPerSecond=.02f,fatiguePerSecond=.01f,staminaRecovery=5,restRecovery=2;
  [SerializeField] CharacterMotion motion;
  [SerializeField] LayerMask obstructionMask;
  public PhysicalCondition Condition=>condition;
  public ActionCoordinator State {get;}=new ActionCoordinator();
  IConsumableSource pending;MonoBehaviour pendingObject;float remaining;
  IConversationEndpoint conversation;MonoBehaviour conversationObject;
  void Update(){
   if(!condition.Conscious){Cancel();return;}
   if(conversation!=null&&!Reachable(conversationObject))EndConversation();
   float dt=Time.deltaTime;if(dt<=0)return;
   bool exerting=motion!=null&&(motion.State==Locomotion.Sprint||motion.State==Locomotion.Run);
   condition.Advance(dt,hungerPerSecond,thirstPerSecond,fatiguePerSecond,exerting?-staminaRecovery:staminaRecovery);
   if(State.Body==BodyAction.Resting||State.Body==BodyAction.Sleeping)condition.Rest(restRecovery*dt);
   if(pending!=null){if(!Reachable(pendingObject)){CancelConsumption();return;}remaining-=dt;if(remaining<=0){var source=pending;CancelConsumption();if(source.TryConsume(this,out var nutrition))condition.Nourish(nutrition.Food,nutrition.Water);}}
  }
  // Offscreen NPCs advance using world-clock elapsed time; default tuning is calibrated
  // to Covenant's existing sixty simulated seconds per gameplay second. No offline catch-up.
  public void AdvanceAbstract(float simulatedSeconds,bool moving,bool resting)
  {
   if(simulatedSeconds<=0||!condition.Conscious)return;
   float dt=simulatedSeconds/60f;
   condition.Advance(dt,hungerPerSecond,thirstPerSecond,fatiguePerSecond,moving?-staminaRecovery:staminaRecovery);
   if(resting)condition.Rest(restRecovery*dt);
  }
  bool Reachable(MonoBehaviour target){if(target==null||!target.isActiveAndEnabled||!condition.Conscious)return false;if(target.gameObject==gameObject)return true;var delta=target.transform.position-transform.position;return delta.sqrMagnitude<=interactionRange*interactionRange&&!Physics.Linecast(transform.position,target.transform.position,obstructionMask,QueryTriggerInteraction.Ignore);}
  public bool Interact(MonoBehaviour target){if(!Reachable(target)||!(target is IWorldInteraction interaction)||!interaction.CanInteract(this)||!State.TryBody(BodyAction.Manipulating))return false;try{return interaction.TryInteract(this);}finally{State.TryBody(BodyAction.None);}}
  public bool Consume(MonoBehaviour target,bool drink,float duration){if(!Reachable(target)||!(target is IConsumableSource source)||!source.CanConsume(this)||State.Speech==SpeechAction.Speaking||State.Speech==SpeechAction.Shouting||!State.TryBody(drink?BodyAction.Drinking:BodyAction.Eating))return false;pending=source;pendingObject=target;remaining=Mathf.Max(.01f,duration);return true;}
  public void CancelConsumption(){if(pending==null)return;pending=null;pendingObject=null;remaining=0;State.TryBody(BodyAction.None);}
  public bool BeginConversation(MonoBehaviour target){if(conversation!=null||!Reachable(target)||!(target is IConversationEndpoint endpoint)||!State.TrySpeech(SpeechAction.Listening))return false;if(!endpoint.TryBegin(this)){State.TrySpeech(SpeechAction.Silent);return false;}conversation=endpoint;conversationObject=target;return true;}
  public void EndConversation(){var endpoint=conversation;conversation=null;conversationObject=null;State.TrySpeech(SpeechAction.Silent);endpoint?.End(this);}
  public bool Rest(bool sleep){if(!condition.Conscious)return false;return State.TryBody(sleep?BodyAction.Sleeping:BodyAction.Resting);}
  public void Cancel(){CancelConsumption();EndConversation();State.Interrupt();}
  void OnDisable(){Cancel();}
 }
}