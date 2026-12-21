using System;
using UnityEngine;
using Covenant.WorldMemory;
namespace Covenant.UnityHost {
public sealed class VillageHost:MonoBehaviour {
 public WorldMind World {get;private set;}
 void Awake(){
 World=new WorldMind();
 World.Register("keeper",new PersonalityProfile(.2f,.5f,.8f,.5f,.2f,.7f,.2f,.6f),Array.Empty<Relationship>());
 var npc=GameObject.CreatePrimitive(PrimitiveType.Capsule);npc.name="Keeper";npc.transform.position=new Vector3(0,1,0);
 }
}}
