using UnityEngine;
using Covenant.Combat;
using Covenant.Inventory;
using Covenant.Characters.Actions;
namespace Covenant.Spawning {
 public sealed class DefeatLoot:MonoBehaviour,IWorldInteraction,ISpawnInitialiser {
 [SerializeField] Combatant combat;[SerializeField] LootTable table;
 SpawnInstance instance;int seed;string generationId;[SerializeField] Covenant.Quests.QuestEventBridge quests;bool ready;InventorySnapshot loot;
 public void Initialise(string id,SpawnDefinition definition,int quantity){generationId=id;instance=GetComponentInParent<SpawnInstance>();unchecked{seed=17;foreach(char c in id)seed=seed*31+c;}var record=instance?.Director?.Registry.Get(instance.Id);ready=!string.IsNullOrEmpty(record?.PendingLoot);loot=ready?JsonUtility.FromJson<InventorySnapshot>(record.PendingLoot):null;if(ready&&combat!=null){combat.Actions.Condition.Damage(combat.Health);combat.RestoreOutcome(CombatOutcome.Defeated,1);combat.enabled=false;}}
 void Update()=>FlushDefeat();
 public void FlushDefeat(){if(!ready&&combat!=null&&combat.Outcome==CombatOutcome.Defeated){ready=true;loot=table==null?new InventorySnapshot{Stacks=System.Array.Empty<ItemStack>()}:table.Roll(seed);var record=instance?.Director?.Registry.Get(instance.Id);if(record!=null){record.PendingLoot=JsonUtility.ToJson(loot);(quests!=null?quests:Covenant.Quests.QuestEventBridge.Instance)?.Defeated(generationId,record.DefinitionId);}}}
 public bool CanInteract(CharacterActions actor)=>ready&&instance!=null&&actor!=null&&actor.Condition.Conscious&&actor.GetComponent<InventoryOwner>()!=null;
 public bool TryInteract(CharacterActions actor){if(!CanInteract(actor))return false;var bag=actor.GetComponent<InventoryOwner>().Inventory;var before=bag.Capture();foreach(var item in loot.Stacks)if(!bag.Add(item.ItemId,item.Quantity)){bag.Restore(before);return false;}if(!bag.Credit(loot.Gold)||!instance.Consume()){bag.Restore(before);return false;}ready=false;foreach(var item in loot.Stacks)(quests!=null?quests:Covenant.Quests.QuestEventBridge.Instance)?.Collected(generationId+":"+item.ItemId,item.ItemId,item.Quantity);return true;}
 }
}