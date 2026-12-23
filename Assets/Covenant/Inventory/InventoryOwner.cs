using UnityEngine;
using Covenant.Persistence;
namespace Covenant.Inventory {
 [DefaultExecutionOrder(-100)]
 public sealed class InventoryOwner:MonoBehaviour,IOptionalSaveParticipant {
 [SerializeField] string stableId;[SerializeField] ItemCatalogue catalogue;[SerializeField,Min(1)]int slots=32;[SerializeField,Min(0)]float capacity=50;
 [SerializeField] WorldSaveService service;
 bool registered;string baseline;
 public InventoryModel Inventory{get;private set;}public ItemCatalogue Catalogue=>catalogue;public string SaveKey=>"inventory:"+stableId;
 public string DefaultPayload=>baseline;
 void Awake(){if(catalogue!=null){Inventory=new InventoryModel(catalogue,slots,capacity);baseline=Capture();}}
 public void ConfigureRuntime(string id,ItemCatalogue items,long startingGold,string food,string water){
  if(Inventory!=null) return;
  stableId=id;catalogue=items;Inventory=new InventoryModel(catalogue,slots,capacity);
  Inventory.Credit(startingGold);Inventory.Add(food,2);Inventory.Add(water,2);baseline=Capture();Register();
 }
 void Register(){if(registered||Inventory==null||string.IsNullOrWhiteSpace(stableId)||!isActiveAndEnabled)return;if(service==null)service=WorldSaveService.Instance;if(service!=null){service.Register(this);registered=true;}}
 void OnEnable(){Register();}
 void OnDisable(){if(registered)service?.Unregister(this);registered=false;}
 public string Capture()=>JsonUtility.ToJson(Inventory.Capture());
 public void Validate(string payload)=>Inventory.Validate(JsonUtility.FromJson<InventorySnapshot>(payload));
 public void Restore(string payload)=>Inventory.Restore(JsonUtility.FromJson<InventorySnapshot>(payload));
 }
}
