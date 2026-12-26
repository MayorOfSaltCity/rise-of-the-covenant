using System;
using UnityEngine;
using Covenant.WorldMemory;
namespace Covenant.Integration {
 public sealed class NpcIdentity:MonoBehaviour {
 [SerializeField] string identity,occupation,canonId,displayName,biography,homeSettlement;
 [SerializeField,Range(0,1)] float aggression=.5f,courage=.5f,empathy=.5f,resilience=.5f,impulsivity=.5f,attachment=.5f,vengefulness=.5f,selfPreservation=.5f;
 public void ConfigureIdentity(string id){identity=id;}
 public void ConfigureCharacterSheet(string id,string canon,string name,string history,string settlement){ConfigureIdentity(id);canonId=canon;displayName=name;biography=history;homeSettlement=settlement;}
 public void SetOccupation(string value){occupation=value;}
 public void SetHomeSettlement(string value){homeSettlement=value;}
 public string CanonId=>canonId;public string DisplayName=>displayName;public string Biography=>biography;public string HomeSettlement=>homeSettlement;
 public string Id=>identity;public string Occupation=>occupation;
 public PersonalityProfile Personality=>new PersonalityProfile(aggression,courage,empathy,resilience,impulsivity,attachment,vengefulness,selfPreservation);
 public EmotionalState Emotion{get;private set;}
 public void SetEmotion(EmotionalState value){Emotion=value;}
 }
}