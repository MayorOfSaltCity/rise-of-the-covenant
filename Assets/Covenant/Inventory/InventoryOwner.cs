using UnityEngine;
using Covenant.Persistence;
namespace Covenant.Inventory {
 [DefaultExecutionOrder(-100)]
 public sealed class InventoryOwner:MonoBehaviour,ISaveParticipant {
 [SerializeField] string stableId;[SerializeField] ItemCatalogue catalogue;[SerializeField,Min(1)]int slots=32;[SerializeField,Min(0)]float capacity=50;
 [SerializeField] WorldSaveService service;
 public InventoryModel Inventory{get;private set;}public ItemCatalogue Catalogue=>catalogue;public string SaveKey=>"inventory:"+stableId;
 void Awake(){if(catalogue!=null)Inventory=new InventoryModel(catalogue,slots,capacity);}
 public void ConfigureRuntime(string id,ItemCatalogue definitions){if(Inventory!=null)return;service?.Unregister(this);stableId=id;catalogue=definitions;Inventory=new InventoryModel(catalogue,slots,capacity);service=WorldSaveService.Instance;service?.Register(this);}
 void OnEnable(){if(service==null)service=WorldSaveService.Instance;if(Inventory!=null)service?.Register(this);}
 void OnDisable(){service?.Unregister(this);}
 public string Capture()=>JsonUtility.ToJson(Inventory.Capture());
 public void Validate(string payload)=>Inventory.Validate(JsonUtility.FromJson<InventorySnapshot>(payload));
 public void Restore(string payload)=>Inventory.Restore(JsonUtility.FromJson<InventorySnapshot>(payload));
 }
 }