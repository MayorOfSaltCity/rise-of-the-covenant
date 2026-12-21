using System;
using UnityEngine;
using Covenant.Combat;
namespace Covenant.Inventory {
 public enum ItemKind {Material,Consumable,Weapon,Armour,Quest,Tool,Miscellaneous}
 public enum EquipmentSlot {MainHand,OffHand,Head,Chest,Legs,Feet,Accessory}
 [CreateAssetMenu(menuName="Covenant/Item")]
 public sealed class ItemDefinition:ScriptableObject {
 public string Id,DisplayName;public bool Unique;public GameObject EquippedPrefab;[TextArea]public string Description;public ItemKind Kind;[Min(1)]public int MaxStack=1;[Min(0)]public float Weight;[Min(0)]public int BaseValue;public Sprite Icon;public GameObject WorldPrefab;public EquipmentSlot Slot;public WeaponDefinition Weapon;public ArmourDefinition Armour;[Min(0)]public float Food,Water;
 }
 [CreateAssetMenu(menuName="Covenant/Item Catalogue")]
 public sealed class ItemCatalogue:ScriptableObject {
 [SerializeField] ItemDefinition[] items;
 public void Configure(ItemDefinition[] definitions){items=definitions;}
 public ItemDefinition Find(string id){foreach(var item in items??Array.Empty<ItemDefinition>())if(item!=null&&item.Id==id)return item;return null;}
 }
 [Serializable] public sealed class ItemStack {public string ItemId;public int Quantity;}
 }