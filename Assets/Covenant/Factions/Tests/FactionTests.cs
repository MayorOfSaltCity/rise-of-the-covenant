using NUnit.Framework;
using UnityEngine;
namespace Covenant.Factions.Tests {
 public sealed class FactionTests {
 [Test]public void NeutralWithoutDirector(){var go=new GameObject();try{var rules=go.AddComponent<FactionRules>();Assert.AreEqual(1f,rules.PriceMultiplier("test",true));Assert.IsFalse(rules.Access("test",0));Assert.IsFalse(rules.Hostile("a","b"));}finally{Object.DestroyImmediate(go);}}
 }
}