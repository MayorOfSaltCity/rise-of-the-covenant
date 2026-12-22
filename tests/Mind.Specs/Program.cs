using Covenant.WorldMemory;
using System.Text.Json;
var model=new MemoryModel(); var id=Guid.NewGuid(); var now=DateTimeOffset.UnixEpoch;
model.Add(new(id,"village","survivor","town",now,"Loss"));
var mind=new NpcMind(model,"survivor",new(1,1,.5f,.4f,.5f,1,1,.5f));
mind.Remember(new(id,new(1,.3f,1,0,1,0,0,0),1,now));
var situation=new SituationalContext(0,1,1,0);
void Check(bool ok){if(!ok)throw new Exception("Mind assertion failed");}
var first=mind.Evaluate(now,60,situation,[]);
Check(mind.Choose(situation)==Response.Confront);
var faded=mind.Evaluate(now.AddDays(365),60,situation,[]);
Check(faded.Anger<first.Anger);
Check(mind.Evaluate(now.AddDays(365),60,situation,[id]).Anger>faded.Anger);
var snapshot=JsonSerializer.Deserialize<MindSnapshot>(JsonSerializer.Serialize(mind.Snapshot()))!;
var restored=NpcMind.Restore(model,"survivor",snapshot);
Check(restored.State==mind.State);
Check(restored.Choose(situation)==mind.Choose(situation));
Console.WriteLine("Mind specifications passed.");
