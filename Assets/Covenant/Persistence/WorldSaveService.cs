using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace Covenant.Persistence {
 [DefaultExecutionOrder(-1000)]
 public sealed class WorldSaveService:MonoBehaviour {
 public static WorldSaveService Instance{get;private set;}
 readonly Dictionary<string,ISaveParticipant> participants=new Dictionary<string,ISaveParticipant>(StringComparer.Ordinal);
 readonly Dictionary<string,string> dormant=new Dictionary<string,string>(StringComparer.Ordinal);
 SaveStorage storage;bool loading;public string Error{get;private set;}
 void Awake(){if(Instance!=null&&Instance!=this){Destroy(this);return;}Instance=this;DontDestroyOnLoad(gameObject);storage=new SaveStorage(System.IO.Path.Combine(Application.persistentDataPath,"saves"));}
 public void Register(ISaveParticipant p){if(p==null||string.IsNullOrWhiteSpace(p.SaveKey))throw new ArgumentException("Invalid participant");participants.Add(p.SaveKey,p);if(!loading&&dormant.TryGetValue(p.SaveKey,out var data)){try{p.Validate(data);p.Restore(data);}catch{participants.Remove(p.SaveKey);throw;}}}
 public void Unregister(ISaveParticipant p){if(p==null||!participants.TryGetValue(p.SaveKey,out var current)||!ReferenceEquals(current,p))return;if(!loading){try{dormant[p.SaveKey]=p.Capture();}catch(Exception e){Error=e.Message;}}participants.Remove(p.SaveKey);}
 public void BeginSceneLoad(){loading=true;}
 public void EndSceneLoad(){loading=false;}
 public void ResetWorld(){dormant.Clear();}
 public bool Save(string slot){try{if(loading)throw new InvalidOperationException("Load in progress");var all=new Dictionary<string,string>(dormant);foreach(var p in participants)all[p.Key]=p.Value.Capture();var entries=new List<SaveEntry>();foreach(var p in all)entries.Add(new SaveEntry{Key=p.Key,Payload=p.Value});storage.Write(slot,new SaveDocument{Scene=SceneManager.GetActiveScene().path,CreatedUtc=DateTime.UtcNow.ToString("O"),Entries=entries.ToArray()});Error=null;return true;}catch(Exception e){Error=e.Message;return false;}}
 public bool Load(string slot){try{var doc=storage.Read(slot);if(doc.Scene!=SceneManager.GetActiveScene().path)throw new InvalidOperationException("Incorrect scene");var incoming=new Dictionary<string,string>();foreach(var entry in doc.Entries){if(entry==null||string.IsNullOrWhiteSpace(entry.Key)||entry.Payload==null)throw new InvalidOperationException("Invalid entry");incoming.Add(entry.Key,entry.Payload);}var rollback=new List<SaveEntry>();foreach(var p in participants){if(!incoming.TryGetValue(p.Key,out var data)){if(!(p.Value is IOptionalSaveParticipant optional)||optional.DefaultPayload==null)throw new InvalidOperationException("Missing active participant "+p.Key);data=optional.DefaultPayload;incoming.Add(p.Key,data);}p.Value.Validate(data);rollback.Add(new SaveEntry{Key=p.Key,Payload=p.Value.Capture()});}int applied=0;try{foreach(var entry in rollback){applied++;participants[entry.Key].Restore(incoming[entry.Key]);}}catch{for(int i=applied-1;i>=0;i--){try{participants[rollback[i].Key].Restore(rollback[i].Payload);}catch(Exception e){Debug.LogException(e);}}throw;}dormant.Clear();foreach(var p in incoming)dormant.Add(p.Key,p.Value);Error=null;return true;}catch(Exception e){Error=e.Message;return false;}}
 public string SceneFor(string slot)=>storage.Read(slot).Scene;public bool Exists(string slot)=>storage.Exists(slot);public string[] Slots()=>storage.Slots();
 void OnDestroy(){if(Instance==this)Instance=null;}
 }
}