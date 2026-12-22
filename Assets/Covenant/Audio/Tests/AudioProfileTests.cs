using NUnit.Framework;
using UnityEngine;
namespace Covenant.Audio.Tests {public sealed class AudioProfileTests {
 [Test]public void ProfileDoesNotRequireEmbeddedMusic(){var p=ScriptableObject.CreateInstance<MusicProfile>();try{p.ExplorationKey="region/intro";Assert.IsNull(p.Exploration);Assert.AreEqual("region/intro",p.ExplorationKey);}finally{Object.DestroyImmediate(p);}}
 }}