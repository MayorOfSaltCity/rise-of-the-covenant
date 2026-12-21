using UnityEngine;
using Covenant.Characters.Actions;
namespace Covenant.Inventory {
 public sealed class ItemContainer:MonoBehaviour,IWorldInteraction {
 [SerializeField] InventoryOwner contents;[SerializeField] float range=2.5f;
 public bool CanInteract(CharacterActions actor)=>actor!=null&&actor.Condition.Conscious&&contents!=null&&Vector3.Distance(actor.transform.position,transform.position)<=range;
 public bool TryInteract(CharacterActions actor)=>CanInteract(actor);
 public bool Take(CharacterActions actor,string id,int count){if(!CanInteract(actor))return false;var target=actor.GetComponent<InventoryOwner>();return target!=null&&contents.Inventory.TransferTo(target.Inventory,id,count);}
 public bool Deposit(CharacterActions actor,string id,int count){if(!CanInteract(actor))return false;var source=actor.GetComponent<InventoryOwner>();return source!=null&&source.Inventory.TransferTo(contents.Inventory,id,count);}
 }
 }