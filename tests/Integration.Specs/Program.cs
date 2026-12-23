using Covenant.WorldMemory;
var w=new WorldMind();var t=DateTimeOffset.UnixEpoch;var id=Guid.NewGuid();
w.Memory.Add(new(id,"village","survivor","town",t,"Community destroyed"));
w.Describe("survivor",new(id,FactKind.Harm,"Iren","village",1));
var fighter=new PersonalityProfile(1,1,.5f,.4f,.5f,1,1,.5f);
w.Register("survivor",fighter,[new("village",1,1)]);
w.Register("stranger",fighter,[]);
var s=new SituationalContext(0,1,1,0);
void Check(bool ok){if(!ok)throw new Exception("Integration assertion failed");}
Check(w.Evaluate("stranger","Iren",t,60,s)==default);
Check(w.Evaluate("survivor","Iren",t,60,s).Anger>0);
Check(w.Choose("survivor",s)==Response.Confront);
var copy=WorldMind.Load(w.Save());
Check(copy.Choose("survivor",s)==Response.Confront);
Check(copy.Infer("stranger","Iren").Length==0);
PopulationRosterSpecs.Run();
GovernmentSpecs.Run();
Console.WriteLine("Integration specifications passed.");
