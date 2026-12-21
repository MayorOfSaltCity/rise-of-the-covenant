using System;
using Covenant.Core;
namespace Covenant.UI {
 public enum MenuPage { Main, Pause, Settings, Load, Save, Inventory, Character, Journal, Map, Credits }
 public sealed class MenuNavigation {
  public MenuPage Current {get;private set;}=MenuPage.Main;
  MenuPage root=MenuPage.Main;
  public void Reset(GameMode mode){root=mode==GameMode.Pause?MenuPage.Pause:MenuPage.Main;Current=root;}
  public bool Open(MenuPage page){
   if(page==root){Current=root;return true;}
   bool allowed=page==MenuPage.Settings||page==MenuPage.Load||(root==MenuPage.Main&&page==MenuPage.Credits)||(root==MenuPage.Pause&&(page==MenuPage.Save||page==MenuPage.Inventory||page==MenuPage.Character||page==MenuPage.Journal||page==MenuPage.Map));
   if(allowed)Current=page;return allowed;
  }
  public void Back(){Current=root;}
 }
}