using NUnit.Framework;
using UnityEngine;
namespace Covenant.Animation.Tests {public sealed class SocketTests {
 [Test]public void MissingSocketRejectsAttachment(){var g=new GameObject();try{var sockets=g.AddComponent<EquipmentSockets>();Assert.IsFalse(sockets.Attach("missing",g));}finally{Object.DestroyImmediate(g);}}
 }}