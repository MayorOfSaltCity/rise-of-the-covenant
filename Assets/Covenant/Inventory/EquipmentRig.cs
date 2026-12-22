using System;
using System.Collections.Generic;
using UnityEngine;
using Covenant.Combat;
namespace Covenant.Inventory {
 [Serializable] public sealed class EquipmentSocket {public EquipmentSlot Slot;public Transform Bone;}
 public sealed class EquipmentRig:MonoBehaviour,IEquipmentPresentation {
 [SerializeField] AttackController attacks;[SerializeField] Combatant combat;[SerializeField] EquipmentSocket[] sockets;
 readonly Dictionary<EquipmentSlot,GameObject> visuals=new Dictionary<EquipmentSlot,GameObject>();
 readonly Dictionary<EquipmentSlot,ItemDefinition> items=new Dictionary<EquipmentSlot,ItemDefinition>();
 public void Apply(EquipmentSlot slot,ItemDefinition item){if(visuals.TryGetValue(slot,out var old)){Destroy(old);visuals.Remove(slot);}if(item==null)items.Remove(slot);else items[slot]=item;
 if(item!=null&&item.EquippedPrefab!=null)foreach(var socket in sockets??Array.Empty<EquipmentSocket>()){if(socket==null||socket.Slot!=slot||socket.Bone==null)continue;visuals[slot]=Instantiate(item.EquippedPrefab,socket.Bone,false);break;}
 if(slot==EquipmentSlot.MainHand)attacks?.Equip(item==null?null:item.Weapon);
 float remaining=1;foreach(var equipped in items.Values)if(equipped.Armour!=null)remaining*=1-Mathf.Clamp01(equipped.Armour.Reduction);combat?.SetEquipmentReduction(1-remaining);}
 }
}