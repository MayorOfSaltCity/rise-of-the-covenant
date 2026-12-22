using System;
using UnityEngine;
namespace Covenant.Persistence {
 public sealed class TransformSave:MonoBehaviour,ISaveParticipant {
 [SerializeField] WorldSaveService service;[SerializeField] string stableId;
 [Serializable] sealed class State {public Vector3 Position;public Quaternion Rotation;}
 public string SaveKey=>"transform:"+stableId;
 void OnEnable(){if(service!=null)service.Register(this);}
 void OnDisable(){if(service!=null)service.Unregister(this);}
 public string Capture()=>JsonUtility.ToJson(new State{Position=transform.position,Rotation=transform.rotation});
 public void Validate(string payload){if(JsonUtility.FromJson<State>(payload)==null)throw new ArgumentException("Invalid transform");}
 public void Restore(string payload){var s=JsonUtility.FromJson<State>(payload);var controller=GetComponent<CharacterController>();bool enabled=controller!=null&&controller.enabled;if(enabled)controller.enabled=false;try{transform.SetPositionAndRotation(s.Position,s.Rotation);}finally{if(enabled)controller.enabled=true;}}
 }
 }