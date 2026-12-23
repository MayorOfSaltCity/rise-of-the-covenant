using UnityEngine;
using Covenant.Characters.Actions;
namespace Covenant.Inventory {
 public interface IContainerConsequence {void Taken(CharacterActions actor,string faction,string item,int count);}
 public sealed class ItemContainer:MonoBehaviour,IWorldInteraction {
 public static event System.Action<ItemContainer,CharacterActions,string,string,int> ProtectedItemTaken;
 [SerializeField] InventoryOwner contents;[SerializeField] string protectedFaction;[SerializeField] MonoBehaviour consequence;[SerializeField] float range=2.5f;
 public bool CanInteract(CharacterActions actor)=>actor!=null&&actor.Condition.Conscious&&contents!=null&&Vector3.Distance(actor.transform.position,transform.position)<=range;
 public bool TryInteract(CharacterActions actor)=>CanInteract(actor);
 public bool Take(CharacterActions actor,string id,int count){if(!CanInteract(actor))return false;var target=actor.GetComponent<InventoryOwner>();if(target==null||!contents.Inventory.TransferTo(target.Inventory,id,count))return false;if(!string.IsNullOrEmpty(protectedFaction)){(consequence as IContainerConsequence)?.Taken(actor,protectedFaction,id,count);ProtectedItemTaken?.Invoke(this,actor,protectedFaction,id,count);}return true;}
 public bool Deposit(CharacterActions actor,string id,int count){if(!CanInteract(actor))return false;var source=actor.GetComponent<InventoryOwner>();return source!=null&&source.Inventory.TransferTo(contents.Inventory,id,count);}
 }
 }