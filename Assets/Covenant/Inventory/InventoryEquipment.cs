using System;
using System.Collections.Generic;
using UnityEngine;
using Covenant.Persistence;
namespace Covenant.Inventory {
 [Serializable] public sealed class EquippedItem {public EquipmentSlot Slot;public string ItemId;}
 [Serializable] public sealed class EquipmentSnapshot {public EquippedItem[] Items;}
 public interface IEquipmentPresentation {void Apply(EquipmentSlot slot,ItemDefinition item);}
 public sealed class InventoryEquipment:MonoBehaviour,ISaveParticipant {
 [SerializeField] InventoryOwner owner;[SerializeField] MonoBehaviour presentation;[SerializeField] WorldSaveService service;[SerializeField] string stableId;
 readonly Dictionary<EquipmentSlot,string> equipped=new Dictionary<EquipmentSlot,string>();
 public string SaveKey=>"equipment:"+stableId;
 public float Weight{get{float total=0;foreach(var id in equipped.Values)total+=owner.Catalogue.Find(id).Weight;return total;}}
 int EquippedCount(string id){int n=0;foreach(var value in equipped.Values)if(value==id)n++;return n;}
 void OnEnable(){owner.Inventory.EquippedWeight=()=>Weight;owner.Inventory.EquippedQuantity=EquippedCount;if(service==null)service=WorldSaveService.Instance;service?.Register(this);}
 void OnDisable(){service?.Unregister(this);}
 public ItemDefinition Get(EquipmentSlot slot)=>equipped.TryGetValue(slot,out var id)?owner.Catalogue.Find(id):null;
 public bool Equip(string id){var item=owner.Catalogue.Find(id);if(item==null||(item.Kind!=ItemKind.Weapon&&item.Kind!=ItemKind.Armour)||owner.Inventory.Quantity(id)<1)return false;var before=owner.Inventory.Capture();var old=Get(item.Slot);if(!owner.Inventory.Remove(id,1))return false;equipped.Remove(item.Slot);equipped[item.Slot]=id;if(old!=null&&!owner.Inventory.Add(old.Id,1)){equipped[item.Slot]=old.Id;owner.Inventory.Restore(before);return false;}(presentation as IEquipmentPresentation)?.Apply(item.Slot,item);return true;}
 public bool Unequip(EquipmentSlot slot){var item=Get(slot);if(item==null)return false;equipped.Remove(slot);if(!owner.Inventory.Add(item.Id,1)){equipped[slot]=item.Id;return false;}(presentation as IEquipmentPresentation)?.Apply(slot,null);return true;}
 public string Capture(){var items=new List<EquippedItem>();foreach(var p in equipped)items.Add(new EquippedItem{Slot=p.Key,ItemId=p.Value});return JsonUtility.ToJson(new EquipmentSnapshot{Items=items.ToArray()});}
 public void Validate(string payload){var s=JsonUtility.FromJson<EquipmentSnapshot>(payload);if(s==null||s.Items==null)throw new ArgumentException("Invalid equipment");var seen=new HashSet<EquipmentSlot>();foreach(var e in s.Items){var item=e==null?null:owner.Catalogue.Find(e.ItemId);if(item==null||item.Slot!=e.Slot||(item.Kind!=ItemKind.Weapon&&item.Kind!=ItemKind.Armour)||!seen.Add(e.Slot))throw new ArgumentException("Invalid equipment slot");}}
 public void Restore(string payload){Validate(payload);foreach(var slot in equipped.Keys)(presentation as IEquipmentPresentation)?.Apply(slot,null);equipped.Clear();foreach(var e in JsonUtility.FromJson<EquipmentSnapshot>(payload).Items){equipped.Add(e.Slot,e.ItemId);(presentation as IEquipmentPresentation)?.Apply(e.Slot,owner.Catalogue.Find(e.ItemId));}}
 }
 }