using UnityEngine;
using Covenant.Characters.Actions;
using Covenant.Inventory;
namespace Covenant.Quests {
 public sealed class QuestGiver:MonoBehaviour,IWorldInteraction {
 [SerializeField] QuestJournal journal;[SerializeField] string giverId,questId;
 public bool CanInteract(CharacterActions actor)=>actor!=null&&actor.Condition.Conscious&&journal!=null;
 public bool TryInteract(CharacterActions actor)=>CanInteract(actor)&&journal.Accept(questId,giverId);
 public bool TurnIn(CharacterActions actor,string outcome){var owner=actor==null?null:actor.GetComponent<InventoryOwner>();return CanInteract(actor)&&owner!=null&&journal.Complete(questId,giverId,outcome,owner.Inventory);}
 }
}