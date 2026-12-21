using UnityEngine;
using Covenant.Inventory;
using Covenant.Characters.Actions;
namespace Covenant.Spawning {
 public sealed class WorldItemPickup:MonoBehaviour,IWorldInteraction,ISpawnInitialiser {
 [SerializeField] ItemDefinition item;[SerializeField] int quantity=1;SpawnInstance instance;bool taken;string generationId;[SerializeField] Covenant.Quests.QuestEventBridge quests;
 public void Initialise(string id,SpawnDefinition definition,int count){generationId=id;item=definition.Item;quantity=count;instance=GetComponentInParent<SpawnInstance>();taken=false;}
 public bool CanInteract(CharacterActions actor){var owner=actor==null?null:actor.GetComponent<InventoryOwner>();return !taken&&instance!=null&&item!=null&&owner!=null&&owner.Inventory.CanAdd(item.Id,quantity);}
 public bool TryInteract(CharacterActions actor){if(!CanInteract(actor))return false;var inventory=actor.GetComponent<InventoryOwner>().Inventory;if(!inventory.Add(item.Id,quantity))return false;taken=true;if(instance.Consume()){(quests!=null?quests:Covenant.Quests.QuestEventBridge.Instance)?.Collected(generationId,item.Id,quantity);return true;}taken=false;inventory.Remove(item.Id,quantity);return false;}
 }
 }