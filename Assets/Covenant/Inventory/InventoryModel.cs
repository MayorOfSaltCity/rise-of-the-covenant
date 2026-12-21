using System;
using System.Collections.Generic;
using UnityEngine;
namespace Covenant.Inventory {
 [Serializable] public sealed class InventorySnapshot {public ItemStack[] Stacks;
 public long Gold;}
 public sealed class InventoryModel {
 public Func<float> EquippedWeight=()=>0;public Func<string,int> EquippedQuantity=id=>0;
 readonly ItemCatalogue catalogue;readonly int slots;readonly float capacity;readonly List<ItemStack> stacks=new List<ItemStack>();
 public long Gold{get;private set;} public int Count=>stacks.Count;
 public InventoryModel(ItemCatalogue catalogue,int slots,float capacity){this.catalogue=catalogue??throw new ArgumentNullException(nameof(catalogue));this.slots=Math.Max(1,slots);this.capacity=Mathf.Max(0,capacity);}
 public float Weight{get{float total=0;foreach(var s in stacks)total+=catalogue.Find(s.ItemId).Weight*s.Quantity;return total;}}
 public int Quantity(string id){int total=0;foreach(var s in stacks)if(s.ItemId==id)total=checked(total+s.Quantity);return total;}
 public bool CanAdd(string id,int quantity){var item=catalogue.Find(id);if(item==null||quantity<=0||item.MaxStack<=0||Weight+EquippedWeight()+item.Weight*quantity>capacity||item.Unique&&(long)Quantity(id)+EquippedQuantity(id)+quantity>1)return false;long room=(long)(slots-stacks.Count)*item.MaxStack;foreach(var s in stacks)if(s.ItemId==id)room+=item.MaxStack-s.Quantity;return room>=quantity;}
 public bool Add(string id,int quantity){if(!CanAdd(id,quantity))return false;var item=catalogue.Find(id);foreach(var s in stacks){if(s.ItemId!=id)continue;int n=Math.Min(quantity,item.MaxStack-s.Quantity);s.Quantity+=n;quantity-=n;if(quantity==0)return true;}while(quantity>0){int n=Math.Min(quantity,item.MaxStack);stacks.Add(new ItemStack{ItemId=id,Quantity=n});quantity-=n;}return true;}
 public bool Remove(string id,int quantity){if(quantity<=0||Quantity(id)<quantity)return false;for(int i=stacks.Count-1;i>=0&&quantity>0;i--){var s=stacks[i];if(s.ItemId!=id)continue;int n=Math.Min(quantity,s.Quantity);s.Quantity-=n;quantity-=n;if(s.Quantity==0)stacks.RemoveAt(i);}return true;}
 public bool TransferTo(InventoryModel target,string id,int quantity){if(target==null||target==this||quantity<=0||Quantity(id)<quantity||!target.CanAdd(id,quantity))return false;if(!Remove(id,quantity))return false;if(target.Add(id,quantity))return true;Add(id,quantity);return false;}
 public bool Credit(long amount){if(amount<0||Gold>long.MaxValue-amount)return false;Gold+=amount;return true;}
 public bool Debit(long amount){if(amount<0||amount>Gold)return false;Gold-=amount;return true;}
 public bool Pay(InventoryModel target,long amount){if(target==null||target==this||amount<=0||Gold<amount||target.Gold>long.MaxValue-amount)return false;Debit(amount);target.Credit(amount);return true;}
 public InventorySnapshot Capture(){var copy=new ItemStack[stacks.Count];for(int i=0;i<copy.Length;i++)copy[i]=new ItemStack{ItemId=stacks[i].ItemId,Quantity=stacks[i].Quantity};return new InventorySnapshot{Stacks=copy,Gold=Gold};}
 public void Validate(InventorySnapshot snapshot){if(snapshot==null||snapshot.Stacks==null||snapshot.Gold<0||snapshot.Stacks.Length>slots)throw new ArgumentException("Invalid inventory");double weight=0;var unique=new HashSet<string>();foreach(var s in snapshot.Stacks){var item=s==null?null:catalogue.Find(s.ItemId);if(item==null||s.Quantity<=0||s.Quantity>item.MaxStack)throw new ArgumentException("Invalid stack");if(item.Unique&&(s.Quantity!=1||!unique.Add(s.ItemId)))throw new ArgumentException("Duplicate unique item");weight+=item.Weight*s.Quantity;}if(weight>capacity+.001)throw new ArgumentException("Over capacity");}
 public void Restore(InventorySnapshot snapshot){Validate(snapshot);stacks.Clear();foreach(var s in snapshot.Stacks)stacks.Add(new ItemStack{ItemId=s.ItemId,Quantity=s.Quantity});Gold=snapshot.Gold;}
 }
 }