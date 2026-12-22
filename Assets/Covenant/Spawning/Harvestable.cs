using UnityEngine;
using Covenant.Inventory;
using Covenant.Characters.Actions;
namespace Covenant.Spawning {
 public sealed class Harvestable:MonoBehaviour,IWorldInteraction,ISpawnInitialiser {
 SpawnInstance instance;ItemDefinition item;int quantity;bool harvested;
 public void Initialise(string id,SpawnDefinition definition,int count){instance=GetComponentInParent<SpawnInstance>();item=definition.Item;quantity=count;harvested=false;}
 public bool CanInteract(CharacterActions actor){var owner=actor==null?null:actor.GetComponent<InventoryOwner>();return !harvested&&instance!=null&&item!=null&&owner!=null&&owner.Inventory.CanAdd(item.Id,quantity);}
 public bool TryInteract(CharacterActions actor){if(!CanInteract(actor))return false;var inventory=actor.GetComponent<InventoryOwner>().Inventory;if(!inventory.Add(item.Id,quantity))return false;harvested=true;if(instance.Consume())return true;inventory.Remove(item.Id,quantity);harvested=false;return false;}
 }
}