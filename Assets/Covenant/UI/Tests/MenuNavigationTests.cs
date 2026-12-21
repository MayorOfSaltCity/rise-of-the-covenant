using NUnit.Framework;
using Covenant.Core;
namespace Covenant.UI.Tests {
 public class MenuNavigationTests {
 [Test] public void MainCannotOpenInventory(){var n=new MenuNavigation();n.Reset(GameMode.MainMenu);Assert.IsFalse(n.Open(MenuPage.Inventory));}
 [Test] public void PauseBackReturnsToPause(){var n=new MenuNavigation();n.Reset(GameMode.Pause);Assert.IsTrue(n.Open(MenuPage.Inventory));n.Back();Assert.AreEqual(MenuPage.Pause,n.Current);}
 [Test] public void SettingsAvailableFromBothRoots(){var n=new MenuNavigation();n.Reset(GameMode.MainMenu);Assert.IsTrue(n.Open(MenuPage.Settings));n.Reset(GameMode.Pause);Assert.IsTrue(n.Open(MenuPage.Settings));}
 }
}