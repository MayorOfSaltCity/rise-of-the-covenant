using System;
using System.Collections.Generic;
using UnityEngine;
using Covenant.Inventory;
namespace Covenant.Spawning {
 [Serializable] public sealed class LootEntry {public ItemDefinition Item;[Range(0,1)]public float Chance=1;[Min(1)]public int Minimum=1,Maximum=1;}
 [CreateAssetMenu(menuName="Covenant/Loot Table")]
 public sealed class LootTable:ScriptableObject {
 public LootEntry[] Entries;[Min(0)]public int GoldMinimum,GoldMaximum;
 public InventorySnapshot Roll(int seed){var rng=new System.Random(seed);var items=new List<ItemStack>();foreach(var entry in Entries??Array.Empty<LootEntry>()){if(entry==null||entry.Item==null||entry.Minimum<1||entry.Maximum<entry.Minimum||entry.Maximum==int.MaxValue||rng.NextDouble()>=entry.Chance)continue;int n=rng.Next(entry.Minimum,entry.Maximum+1);if(entry.Item.Unique)n=1;while(n>0&&entry.Item.MaxStack>0){int count=Math.Min(n,entry.Item.MaxStack);items.Add(new ItemStack{ItemId=entry.Item.Id,Quantity=count});n-=count;}}int min=Math.Max(0,GoldMinimum),max=Math.Max(min,Math.Min(int.MaxValue-1,GoldMaximum));return new InventorySnapshot{Stacks=items.ToArray(),Gold=min==int.MaxValue?min:rng.Next(min,max+1)};}
 }
 }