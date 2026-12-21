using UnityEngine;
using Covenant.Characters.Actions;
namespace Covenant.Inventory {
 public sealed class InventoryConsumable:MonoBehaviour,IConsumableSource {
 [SerializeField] InventoryOwner owner;[SerializeField] string itemId;
 public void Select(string id){itemId=id;}
 public bool CanConsume(CharacterActions actor){var item=owner==null?null:owner.Catalogue.Find(itemId);return actor!=null&&owner!=null&&actor.gameObject==owner.gameObject&&item!=null&&item.Kind==ItemKind.Consumable&&owner.Inventory.Quantity(itemId)>0;}
 public bool TryConsume(CharacterActions actor,out Nutrition nutrition){nutrition=default;if(!CanConsume(actor))return false;var item=owner.Catalogue.Find(itemId);if(!owner.Inventory.Remove(itemId,1))return false;nutrition=new Nutrition(item.Food,item.Water);return true;}
 }
 }