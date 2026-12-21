using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace Covenant.Persistence {
 public sealed class WorldSaveService:MonoBehaviour {
 readonly Dictionary<string,ISaveParticipant> participants=new Dictionary<string,ISaveParticipant>(StringComparer.Ordinal);
 SaveStorage storage; public string Error{get;private set;}
 void Awake(){storage=new SaveStorage(System.IO.Path.Combine(Application.persistentDataPath,"saves"));}
 public void Register(ISaveParticipant participant){if(participant==null||string.IsNullOrWhiteSpace(participant.SaveKey))throw new ArgumentException("Invalid participant");participants.Add(participant.SaveKey,participant);}
 public void Unregister(ISaveParticipant participant){if(participant!=null&&participants.TryGetValue(participant.SaveKey,out var current)&&ReferenceEquals(current,participant))participants.Remove(participant.SaveKey);}
 public bool Save(string slot){try{var entries=new List<SaveEntry>();foreach(var p in participants)entries.Add(new SaveEntry{Key=p.Key,Payload=p.Value.Capture()});storage.Write(slot,new SaveDocument{Scene=SceneManager.GetActiveScene().path,CreatedUtc=DateTime.UtcNow.ToString("O"),Entries=entries.ToArray()});Error=null;return true;}catch(Exception e){Error=e.Message;return false;}}
 public bool Load(string slot){try{var doc=storage.Read(slot);if(doc.Scene!=SceneManager.GetActiveScene().path)throw new InvalidOperationException("Load the saved scene before restoring");var seen=new HashSet<string>();var rollback=new List<SaveEntry>();foreach(var entry in doc.Entries){if(entry==null||!seen.Add(entry.Key)||!participants.TryGetValue(entry.Key,out var p))throw new InvalidOperationException("Missing or duplicate save participant");p.Validate(entry.Payload);rollback.Add(new SaveEntry{Key=entry.Key,Payload=p.Capture()});}if(seen.Count!=participants.Count)throw new InvalidOperationException("Save participant set differs");int applied=0;try{foreach(var entry in doc.Entries){applied++;participants[entry.Key].Restore(entry.Payload);}}catch{for(int i=applied-1;i>=0;i--)participants[rollback[i].Key].Restore(rollback[i].Payload);throw;}Error=null;return true;}catch(Exception e){Error=e.Message;return false;}}
 public string SceneFor(string slot)=>storage.Read(slot).Scene;
 public bool Exists(string slot)=>storage.Exists(slot);
 public string[] Slots()=>storage.Slots();
 }
 }