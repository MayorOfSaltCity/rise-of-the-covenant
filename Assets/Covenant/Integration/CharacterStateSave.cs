using System;
using UnityEngine;
using Covenant.Persistence;
using Covenant.Characters.Actions;
using Covenant.Combat;
namespace Covenant.Integration {
 public sealed class CharacterStateSave:MonoBehaviour,ISaveParticipant {
 [SerializeField] WorldSaveService service;[SerializeField] string stableId;[SerializeField] CharacterActions actions;[SerializeField] Combatant combat;
 [Serializable] sealed class State {public float Health,Stamina,Hunger,Thirst,Fatigue,Injury;public CombatOutcome Outcome;}
 public string SaveKey=>"character:"+stableId;
 void OnEnable(){service?.Register(this);}void OnDisable(){service?.Unregister(this);}
 public string Capture(){var c=actions.Condition;return JsonUtility.ToJson(new State{Health=c.Health,Stamina=c.Stamina,Hunger=c.Hunger,Thirst=c.Thirst,Fatigue=c.Fatigue,Injury=combat==null?0:combat.Injury,Outcome=combat==null?CombatOutcome.Active:combat.Outcome});}
 static bool Valid(float v,float max)=>!float.IsNaN(v)&&!float.IsInfinity(v)&&v>=0&&v<=max;
 public void Validate(string payload){var s=JsonUtility.FromJson<State>(payload);if(s==null||!Valid(s.Health,100)||!Valid(s.Stamina,100)||!Valid(s.Hunger,100)||!Valid(s.Thirst,100)||!Valid(s.Fatigue,100)||!Valid(s.Injury,1)||!Enum.IsDefined(typeof(CombatOutcome),s.Outcome))throw new ArgumentException("Invalid character state");}
 public void Restore(string payload){Validate(payload);var s=JsonUtility.FromJson<State>(payload);actions.Cancel();actions.Condition.Restore(s.Health,s.Stamina,s.Hunger,s.Thirst,s.Fatigue);combat?.RestoreOutcome(s.Outcome,s.Injury);}
 }
}