using UnityEngine;
using Covenant.Inventory;
using Covenant.Characters.Actions;
namespace Covenant.Factions {
 public sealed class FactionMerchantView:MonoBehaviour,IWorldInteraction {
 [System.Serializable]public sealed class Offer {public string Item;public int Price=1;}
 [SerializeField] FactionMerchant merchant;[SerializeField] Offer[] offers;[SerializeField,Min(1)]float range=3;
 InventoryOwner customer;Vector2 scroll;string status;
 public bool CanInteract(CharacterActions actor)=>actor!=null&&actor.Condition.Conscious&&merchant!=null&&actor.GetComponent<InventoryOwner>()!=null&&Vector3.Distance(actor.transform.position,transform.position)<=range;
 public bool TryInteract(CharacterActions actor){if(!CanInteract(actor))return false;customer=actor.GetComponent<InventoryOwner>();status="";return true;}
 void OnGUI(){if(customer==null)return;if(!CanInteract(customer.GetComponent<CharacterActions>())){customer=null;return;}var area=new Rect(Screen.width*.15f,Screen.height*.1f,Screen.width*.7f,Screen.height*.8f);GUILayout.BeginArea(area,GUI.skin.box);GUILayout.Label("Merchant | Gold: "+customer.Inventory.Gold);scroll=GUILayout.BeginScrollView(scroll);foreach(var offer in offers??System.Array.Empty<Offer>()){if(offer==null||offer.Price<=0)continue;GUILayout.BeginHorizontal();GUILayout.Label(offer.Item);if(GUILayout.Button("Buy 1"))status=merchant.Trade(customer.Inventory,offer.Item,1,offer.Price,true)?"Purchased":"Trade refused";if(GUILayout.Button("Sell 1"))status=merchant.Trade(customer.Inventory,offer.Item,1,offer.Price,false)?"Sold":"Trade refused";GUILayout.EndHorizontal();}GUILayout.EndScrollView();GUILayout.Label(status);if(GUILayout.Button("Close"))customer=null;GUILayout.EndArea();}
 }
}