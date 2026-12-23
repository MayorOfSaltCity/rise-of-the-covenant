using System;
using System.IO;
using System.Text;
using System.Security.Cryptography;
using UnityEngine;
namespace Covenant.Persistence {
 public sealed class SaveStorage {
 readonly string root;
 public SaveStorage(string directory){root=directory;Directory.CreateDirectory(root);}
 string PathFor(string slot){if(string.IsNullOrEmpty(slot)||slot.Length>48)throw new ArgumentException("Invalid slot");foreach(char c in slot)if(!char.IsLetterOrDigit(c)&&c!='-'&&c!='_')throw new ArgumentException("Invalid slot");return Path.Combine(root,slot+".json");}
 static string Hash(string text){using(var sha=SHA256.Create())return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(text)));}
 public void Write(string slot,SaveDocument document){var path=PathFor(slot);document.Version=2;var payload=JsonUtility.ToJson(document);var envelope=JsonUtility.ToJson(new SaveEnvelope{Payload=payload,Checksum=Hash(payload)});var temp=path+".tmp";using(var stream=new FileStream(temp,FileMode.Create,FileAccess.Write,FileShare.None)){var bytes=Encoding.UTF8.GetBytes(envelope);stream.Write(bytes,0,bytes.Length);stream.Flush(true);}if(File.Exists(path)){File.Replace(temp,path,path+".bak");}else File.Move(temp,path);}
 SaveDocument ReadPath(string path){var e=JsonUtility.FromJson<SaveEnvelope>(File.ReadAllText(path));if(e==null||e.Payload==null||Hash(e.Payload)!=e.Checksum)throw new InvalidDataException("Save checksum mismatch");var doc=JsonUtility.FromJson<SaveDocument>(e.Payload);if(doc==null||doc.Version<1||doc.Version>2||doc.Entries==null)throw new InvalidDataException("Unsupported save version");return SaveMigration.Upgrade(doc);}
 public SaveDocument Read(string slot){var path=PathFor(slot);try{return ReadPath(path);}catch(Exception ex) when(ex is IOException||ex is InvalidDataException||ex is ArgumentException){if(!File.Exists(path+".bak"))throw;return ReadPath(path+".bak");}}
 public bool Exists(string slot)=>File.Exists(PathFor(slot))||File.Exists(PathFor(slot)+".bak");
 public string[] Slots(){var files=Directory.GetFiles(root,"*.json");return Array.ConvertAll(files,Path.GetFileNameWithoutExtension);}
 }
 }