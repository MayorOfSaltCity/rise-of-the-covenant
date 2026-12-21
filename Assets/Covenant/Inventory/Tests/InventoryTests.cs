using NUnit.Framework;
using UnityEngine;
namespace Covenant.Inventory.Tests {
 public sealed class InventoryTests {
 ItemCatalogue catalogue;ItemDefinition item;
 [SetUp]public void Setup(){catalogue=ScriptableObject.CreateInstance<ItemCatalogue>();item=ScriptableObject.CreateInstance<ItemDefinition>();item.Id="test";item.MaxStack=5;item.Weight=1;catalogue.Configure(new[]{item});}
 [TearDown]public void Cleanup(){Object.DestroyImmediate(catalogue);Object.DestroyImmediate(item);}
 [Test]public void StackLimits(){var bag=new InventoryModel(catalogue,2,20);Assert.IsTrue(bag.Add("test",10));Assert.IsFalse(bag.Add("test",1));Assert.AreEqual(2,bag.Count);}
 [Test]public void TransferRejectsFullTarget(){var a=new InventoryModel(catalogue,2,20);var b=new InventoryModel(catalogue,1,1);a.Add("test",3);Assert.IsFalse(a.TransferTo(b,"test",2));Assert.AreEqual(3,a.Quantity("test"));}
 [Test]public void UniqueItem(){item.Unique=true;var bag=new InventoryModel(catalogue,2,20);Assert.IsTrue(bag.Add("test",1));Assert.IsFalse(bag.Add("test",1));}
 [Test]public void EquippedWeight(){var bag=new InventoryModel(catalogue,2,5);bag.EquippedWeight=()=>4;Assert.IsFalse(bag.Add("test",2));}
 [Test]public void GoldTransfer(){var a=new InventoryModel(catalogue,2,20);var b=new InventoryModel(catalogue,2,20);a.Credit(10);Assert.IsTrue(a.Pay(b,7));Assert.AreEqual(3,a.Gold);Assert.AreEqual(7,b.Gold);}
 [Test]public void SnapshotRoundTrip(){var a=new InventoryModel(catalogue,2,20);a.Add("test",3);a.Credit(12);var b=new InventoryModel(catalogue,2,20);b.Restore(a.Capture());Assert.AreEqual(3,b.Quantity("test"));Assert.AreEqual(12,b.Gold);}
 }
}