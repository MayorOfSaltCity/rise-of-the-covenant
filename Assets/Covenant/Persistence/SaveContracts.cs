using System;
namespace Covenant.Persistence {
 public interface ISaveParticipant {string SaveKey{get;}string Capture();void Validate(string payload);void Restore(string payload);}
 // Only newly introduced participants with an explicit immutable baseline may migrate older saves.
 public interface IOptionalSaveParticipant : ISaveParticipant {string DefaultPayload{get;}}
 [Serializable] public sealed class SaveEntry {public string Key,Payload;}
 [Serializable] public sealed class SaveDocument {public int Version=1;public string Scene,CreatedUtc;public SaveEntry[] Entries;}
 [Serializable] public sealed class SaveEnvelope {public string Payload,Checksum;}
 }