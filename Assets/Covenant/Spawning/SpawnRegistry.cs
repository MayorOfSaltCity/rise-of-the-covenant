using System;
using System.Collections.Generic;
namespace Covenant.Spawning {
 public sealed class SpawnRegistry {
 readonly Dictionary<string,SpawnRecord> records=new Dictionary<string,SpawnRecord>(StringComparer.Ordinal);
 public SpawnRecord Get(string id)=>records.TryGetValue(id,out var record)?record:null;
 public bool Eligible(string id,SpawnDefinition definition,double now){var record=Get(id);if(record!=null&&record.DefinitionId!=definition.Id)return false;if(definition.Unique)foreach(var other in records.Values)if(other.DefinitionId==definition.Id&&other.Id!=id)return false;return record==null||!record.Consumed||(!definition.Unique&&definition.Respawn!=RespawnPolicy.Never&&now>=record.EligibleAt);}
 public SpawnRecord Activate(string id,SpawnDefinition definition,double now){if(!Eligible(id,definition,now))return null;var record=Get(id);if(record==null){record=new SpawnRecord{Id=id,DefinitionId=definition.Id};records.Add(id,record);}else if(record.Consumed)record.Generation++;record.Consumed=false;return record;}
 public bool Consume(string id,SpawnDefinition definition,double now){var record=Get(id);if(record==null||record.Consumed||record.DefinitionId!=definition.Id)return false;record.PendingLoot=null;record.Consumed=true;record.EligibleAt=now+Math.Max(0,definition.DelaySeconds);return true;}
 public SpawnSnapshot Capture(){var result=new List<SpawnRecord>();foreach(var r in records.Values)result.Add(Copy(r));return new SpawnSnapshot{Records=result.ToArray()};}
 static SpawnRecord Copy(SpawnRecord r)=>new SpawnRecord{Id=r.Id,DefinitionId=r.DefinitionId,Consumed=r.Consumed,EligibleAt=r.EligibleAt,PendingLoot=r.PendingLoot,Generation=r.Generation};
 public void Validate(SpawnSnapshot s){if(s==null||s.Records==null)throw new ArgumentException("Invalid spawn snapshot");var ids=new HashSet<string>();foreach(var r in s.Records)if(r==null||string.IsNullOrWhiteSpace(r.Id)||string.IsNullOrWhiteSpace(r.DefinitionId)||!ids.Add(r.Id)||r.Generation<0||double.IsNaN(r.EligibleAt)||double.IsInfinity(r.EligibleAt))throw new ArgumentException("Invalid spawn record");}
 public void Restore(SpawnSnapshot s){Validate(s);records.Clear();foreach(var r in s.Records)records.Add(r.Id,Copy(r));}
 }
 }