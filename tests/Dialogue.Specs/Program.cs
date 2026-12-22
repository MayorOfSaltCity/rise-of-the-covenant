using Covenant.Dialogue;
using Covenant.WorldMemory;
var m=new MemoryModel();var id=Guid.NewGuid();var t=DateTimeOffset.UnixEpoch;
m.Add(new(id,"records","keeper","town",t,"secret"));
var request=new DialogueRequest("keeper","Iren","clerk",new("town","rain","winter","evening","rest"),default,default,[],Intent.SmallTalk,null,[new("Missing records","records",id)],[]);
var session=new ConversationSession();var fake=new Fake();var engine=new DialogueEngine(m,fake);
void Check(bool b){if(!b)throw new Exception("Dialogue assertion failed");}
Check(!PromptBuilder.Build(m,request,session).Prompt.Context.Contains("Missing records"));
await engine.SpeakAsync(request,session);
Check(!m.Knows("Iren",id));
var topical=request with {Intent=Intent.Disclosure};
Check(PromptBuilder.Build(m,topical,session).Allowed.Contains(id));
fake.Result=new("I know something.",[id]);
var result=await engine.SpeakAsync(topical,session);
Check(!m.Knows("Iren",id));
engine.ConfirmDisclosure(topical,result,id,t);
Check(m.Knows("Iren",id));
fake.Result=new("secret",[Guid.NewGuid()]);
try{await engine.SpeakAsync(topical,session);throw new Exception("Expected rejection");}catch(InvalidDataException){}
Console.WriteLine("Dialogue specifications passed.");
sealed class Fake:ILanguageModel
{
 public GeneratedDialogue Result=new("Rain again.",[]);
 public Task<GeneratedDialogue> GenerateAsync(DialoguePrompt p,CancellationToken ct)=>Task.FromResult(Result);
}
