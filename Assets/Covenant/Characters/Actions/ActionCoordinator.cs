using System;
namespace Covenant.Characters.Actions {
 public enum Posture { Standing,Crouching,Sitting,Prone }
 public enum BodyAction { None,Eating,Drinking,Manipulating,Attacking,Defending,Resting,Sleeping }
 public enum SpeechAction { Silent,Speaking,Listening,Shouting }
 public sealed class ActionCoordinator {
  public Posture Posture {get;private set;}
  public BodyAction Body {get;private set;}
  public SpeechAction Speech {get;private set;}
  public bool CanMove=>Posture==Posture.Standing||Posture==Posture.Crouching;
  public bool TryPosture(Posture next){if(Body==BodyAction.Sleeping||Body==BodyAction.Attacking||Body==BodyAction.Resting)return false;Posture=next;return true;}
  public bool TryBody(BodyAction next){
   if(next==BodyAction.None){Body=next;return true;}
   if(Body!=BodyAction.None)return false;
   if(next==BodyAction.Sleeping&&(Posture!=Posture.Prone||Speech!=SpeechAction.Silent))return false;
   if(next==BodyAction.Resting&&CanMove)return false;
   if((next==BodyAction.Attacking||next==BodyAction.Defending)&&!CanMove)return false;
   Body=next;return true;
  }
  public bool TrySpeech(SpeechAction next){if(next!=SpeechAction.Silent&&Body==BodyAction.Sleeping)return false;if((next==SpeechAction.Speaking||next==SpeechAction.Shouting)&&(Body==BodyAction.Eating||Body==BodyAction.Drinking))return false;Speech=next;return true;}
  public void Interrupt(){Body=BodyAction.None;Speech=SpeechAction.Silent;}
 }
}