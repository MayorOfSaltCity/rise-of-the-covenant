using UnityEngine;
using UnityEngine.UIElements;
namespace Covenant.Inventory {
 [RequireComponent(typeof(UIDocument))]
 public sealed class InventoryDocument:MonoBehaviour {
 [SerializeField] InventoryOwner owner;[SerializeField] InventoryEquipment equipment;[SerializeField] InventoryConsumable consumable;
 ListView list;Label gold,weight,status;Button equip,use,unequip;DropdownField slot;ItemStack[] rows;
 void OnEnable(){var root=GetComponent<UIDocument>().rootVisualElement;list=root.Q<ListView>("inventory-items");gold=root.Q<Label>("inventory-gold");weight=root.Q<Label>("inventory-weight");status=root.Q<Label>("inventory-status");equip=root.Q<Button>("equip-item");use=root.Q<Button>("use-item");unequip=root.Q<Button>("unequip-item");slot=root.Q<DropdownField>("equipment-slot");if(list!=null){list.makeItem=()=>new Label();list.bindItem=(element,index)=>{var row=rows[index];((Label)element).text=owner.Catalogue.Find(row.ItemId).DisplayName+" × "+row.Quantity;};}if(slot!=null)slot.choices=new System.Collections.Generic.List<string>(System.Enum.GetNames(typeof(EquipmentSlot)));if(equip!=null)equip.clicked+=Equip;if(use!=null)use.clicked+=Use;if(unequip!=null)unequip.clicked+=Unequip;Refresh();}
 void OnDisable(){if(equip!=null)equip.clicked-=Equip;if(use!=null)use.clicked-=Use;if(unequip!=null)unequip.clicked-=Unequip;}
 string Selected()=>list!=null&&rows!=null&&list.selectedIndex>=0&&list.selectedIndex<rows.Length?rows[list.selectedIndex].ItemId:null;
 void Equip(){var id=Selected();Result(id!=null&&equipment!=null&&equipment.Equip(id));}
 void Use(){var id=Selected();Result(id!=null&&consumable!=null&&consumable.Use(id));}
 void Unequip(){Result(slot!=null&&equipment!=null&&System.Enum.TryParse<EquipmentSlot>(slot.value,out var value)&&equipment.Unequip(value));}
 void Result(bool ok){if(status!=null)status.text=ok?"":"Action unavailable";Refresh();}
 public void Refresh(){if(owner==null||owner.Inventory==null)return;rows=owner.Inventory.Capture().Stacks;if(list!=null){list.itemsSource=rows;list.Rebuild();}if(gold!=null)gold.text=owner.Inventory.Gold.ToString();if(weight!=null)weight.text=(owner.Inventory.Weight+(equipment==null?0:equipment.Weight)).ToString("0.0");}
 }
}