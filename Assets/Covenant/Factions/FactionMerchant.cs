using System;
using UnityEngine;
using Covenant.Inventory;
namespace Covenant.Factions {
 public sealed class FactionMerchant:MonoBehaviour {
 [SerializeField] FactionRules rules;[SerializeField] InventoryOwner merchant;[SerializeField] string faction;
 public bool Trade(InventoryModel player,string item,int quantity,long unitPrice,bool buying){if(player==null||merchant==null||rules==null||quantity<=0||unitPrice<=0||!rules.Access(faction,-59))return false;var stock=merchant.Inventory;if(stock==null||stock==player)return false;var seller=buying?stock:player;var buyer=buying?player:stock;long total;try{total=checked((long)Math.Ceiling((decimal)unitPrice*quantity*(decimal)rules.PriceMultiplier(faction,buying)));}catch(OverflowException){return false;}if(buyer.Gold<total||seller.Gold>long.MaxValue-total||seller.Quantity(item)<quantity||!buyer.CanAdd(item,quantity))return false;var a=seller.Capture();var b=buyer.Capture();if(seller.TransferTo(buyer,item,quantity)&&buyer.Pay(seller,total))return true;seller.Restore(a);buyer.Restore(b);return false;}
 }
}