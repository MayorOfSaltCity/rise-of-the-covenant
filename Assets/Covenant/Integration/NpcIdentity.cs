using System;
using UnityEngine;
using Covenant.WorldMemory;
namespace Covenant.Integration {
 public sealed class NpcIdentity:MonoBehaviour {
 [SerializeField] string identity,occupation;
 [SerializeField,Range(0,1)] float aggression=.5f,courage=.5f,empathy=.5f,resilience=.5f,impulsivity=.5f,attachment=.5f,vengefulness=.5f,selfPreservation=.5f;
 public void ConfigureIdentity(string id){identity=id;}
 public string Id=>identity;public string Occupation=>occupation;
 public PersonalityProfile Personality=>new PersonalityProfile(aggression,courage,empathy,resilience,impulsivity,attachment,vengefulness,selfPreservation);
 public EmotionalState Emotion{get;private set;}
 public void SetEmotion(EmotionalState value){Emotion=value;}
 }
}