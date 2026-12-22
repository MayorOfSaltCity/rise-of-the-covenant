using NUnit.Framework;
namespace Covenant.Core.Tests {
 public class GameModesTests {
  [Test] public void BootCannotSkipMenu(){var m=new GameModes();Assert.IsFalse(m.TryEnter(GameMode.Combat));Assert.AreEqual(GameMode.Boot,m.Current);}
  [Test] public void NewGamePath(){var m=new GameModes();Assert.IsTrue(m.TryEnter(GameMode.MainMenu));Assert.IsTrue(m.TryEnter(GameMode.Loading));Assert.IsTrue(m.TryEnter(GameMode.Exploration));Assert.IsTrue(m.AcceptsMovement);}
  [Test] public void PauseRestoresCombat(){var m=new GameModes();m.TryEnter(GameMode.MainMenu);m.TryEnter(GameMode.Loading);m.TryEnter(GameMode.Exploration);m.TryEnter(GameMode.Combat);m.TryEnter(GameMode.Pause);Assert.IsFalse(m.AcceptsMovement);Assert.IsTrue(m.Resume());Assert.AreEqual(GameMode.Combat,m.Current);}
  [Test] public void ConversationAllowsMovementAndCombat(){var m=new GameModes();m.TryEnter(GameMode.MainMenu);m.TryEnter(GameMode.Loading);m.TryEnter(GameMode.Exploration);Assert.IsTrue(m.TryEnter(GameMode.Conversation));Assert.IsTrue(m.AcceptsMovement);Assert.IsTrue(m.TryEnter(GameMode.Combat));}
 }
}