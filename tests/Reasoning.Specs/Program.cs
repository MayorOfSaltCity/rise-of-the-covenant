using Covenant.WorldMemory;
using System.Text.Json;
var m=new MemoryModel(); var t=DateTimeOffset.UnixEpoch; var id=Guid.NewGuid();var q=Guid.NewGuid();var alt=Guid.NewGuid();
m.Add(new(id,"mine","seller","town",t,"location"));
m.Ask(q,"Iren","merchant","mine","town",t);
void Check(bool ok){if(!ok)throw new Exception("Reasoning assertion failed");}
Check(m.Quote("seller",id,"Iren",50,[]).Price==50);
Check(m.Associate("seller",id).Count==0);
m.Share("merchant","seller",q,t);
Check(m.Quote("seller",id,"Iren",50,[]).Price==65);
Check(m.Associate("seller",id).Any(x=>x.To==q));
m.Add(new(alt,"mine","other","town",t,"alternative offer"));
Check(m.Quote("seller",id,"Iren",50,[alt]).Price==65);
m.Share("other","seller",alt,t);
Check(m.Quote("seller",id,"Iren",50,[alt]).Price==43.33m);
var copy=MemoryModel.Restore(JsonSerializer.Deserialize<MemorySnapshot>(JsonSerializer.Serialize(m.Snapshot()))!);
Check(copy.Quote("seller",id,"Iren",50,[alt])==m.Quote("seller",id,"Iren",50,[alt]));
Check(!copy.Knows("stranger",id));
Console.WriteLine("Reasoning specifications passed.");
