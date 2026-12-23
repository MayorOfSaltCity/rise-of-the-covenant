using UnityEngine;
using Covenant.Characters.Actions;
namespace Covenant.Inventory {
 public sealed class InventoryConsumable:MonoBehaviour,IConsumableSource {
 [SerializeField] InventoryOwner owner;[SerializeField] string itemId;
 public void Configure(InventoryOwner source){owner=source;}
 public void Select(string id){var actor=owner==null?null:owner.GetComponent<CharacterActions>();if(actor!=null&&(actor.State.Body==BodyAction.Eating||actor.State.Body==BodyAction.Drinking))return;itemId=id;}
 public bool Use(string id){var actor=owner==null?null:owner.GetComponent<CharacterActions>();if(actor==null||actor.State.Body!=BodyAction.None)return false;Select(id);var item=owner.Catalogue.Find(id);return item!=null&&actor.Consume(this,item.Water>item.Food,2);}
 public bool CanConsume(CharacterActions actor){var item=owner==null?null:owner.Catalogue.Find(itemId);return actor!=null&&owner!=null&&actor.gameObject==owner.gameObject&&item!=null&&item.Kind==ItemKind.Consumable&&owner.Inventory.Quantity(itemId)>0;}
 public bool TryConsume(CharacterActions actor,out Nutrition nutrition){nutrition=default;if(!CanConsume(actor))return false;var item=owner.Catalogue.Find(itemId);if(!owner.Inventory.Remove(itemId,1))return false;nutrition=new Nutrition(item.Food,item.Water);return true;}
 }
 }