using UnityEngine;
using Covenant.Characters.Actions;
using Covenant.Inventory;
namespace Covenant.Quests {
 public sealed class QuestGiver:MonoBehaviour,IWorldInteraction {
 public interface IQuestAccess {bool Allowed(string questId);}
 [SerializeField] MonoBehaviour access;
 [SerializeField] QuestJournal journal;[SerializeField] string giverId,questId;
 public bool CanInteract(CharacterActions actor)=>actor!=null&&actor.Condition.Conscious&&journal!=null&&(access==null||access is IQuestAccess gate&&gate.Allowed(questId));
 public bool TryInteract(CharacterActions actor){if(!CanInteract(actor))return false;bool accepted=journal.Accept(questId,giverId);bool talked=journal.Report(System.Guid.NewGuid().ToString(),ObjectiveKind.Talk,giverId);return accepted||talked;}
 public bool TurnIn(CharacterActions actor,string outcome){var owner=actor==null?null:actor.GetComponent<InventoryOwner>();return CanInteract(actor)&&owner!=null&&journal.Complete(questId,giverId,outcome,owner.Inventory);}
 }
}