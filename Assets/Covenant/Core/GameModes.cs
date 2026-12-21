using System;
namespace Covenant.Core {
 public enum GameMode { Boot, MainMenu, Loading, Exploration, Conversation, Combat, Cinematic, Pause, Transition, Death, Credits }
 public sealed class GameModes {
  public GameMode Current {get;private set;}=GameMode.Boot;
  public GameMode Previous {get;private set;}=GameMode.Boot;
  public bool IsPaused=>Current==GameMode.Pause;
  public bool AcceptsMovement=>Current==GameMode.Exploration||Current==GameMode.Combat||Current==GameMode.Conversation;
  public bool TryEnter(GameMode next){
   if(next==Current)return true;
   if(!CanEnter(next))return false;
   Previous=Current;Current=next;return true;
  }
  public bool Resume()=>Current==GameMode.Pause&&TryEnter(Previous);
  public bool CanEnter(GameMode next){
   switch(Current){
    case GameMode.Boot:return next==GameMode.MainMenu;
    case GameMode.MainMenu:return next==GameMode.Loading||next==GameMode.Credits;
    case GameMode.Loading:return next==GameMode.Exploration||next==GameMode.MainMenu;
    case GameMode.Exploration:return next==GameMode.Conversation||next==GameMode.Combat||next==GameMode.Cinematic||next==GameMode.Pause||next==GameMode.Transition||next==GameMode.Death;
    case GameMode.Conversation:return next==GameMode.Exploration||next==GameMode.Combat||next==GameMode.Cinematic||next==GameMode.Pause||next==GameMode.Death;
    case GameMode.Combat:return next==GameMode.Exploration||next==GameMode.Conversation||next==GameMode.Cinematic||next==GameMode.Pause||next==GameMode.Death;
    case GameMode.Cinematic:return next==GameMode.Exploration||next==GameMode.Combat||next==GameMode.Credits||next==GameMode.Death;
    case GameMode.Pause:return next==Previous||next==GameMode.MainMenu||next==GameMode.Loading;
    case GameMode.Transition:return next==GameMode.Loading||next==GameMode.Exploration||next==GameMode.MainMenu;
    case GameMode.Death:return next==GameMode.Loading||next==GameMode.MainMenu;
    case GameMode.Credits:return next==GameMode.MainMenu;
    default:return false;
   }
  }
 }
}