using NUnit.Framework;
using UnityEngine;
namespace Covenant.Characters.Tests {
 public class MotionIntentTests {
 [Test] public void DiagonalInputIsBounded(){var i=new MotionIntent(new Vector2(1,1),false,false,false);Assert.AreEqual(1,i.Move.magnitude,.001f);}
 [Test] public void DefaultIntentIsNeutral(){var i=default(MotionIntent);Assert.AreEqual(Vector2.zero,i.Move);Assert.IsFalse(i.Jump);}
 }
}