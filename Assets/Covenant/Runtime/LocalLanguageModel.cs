using System;
using System.Net.Http;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
namespace Covenant.Dialogue {
public sealed class LocalLanguageModel : ILanguageModel {
 static readonly SemaphoreSlim inferenceGate=new(1,1);
 readonly Func<int> tokenBudget;
 readonly int cooldownMilliseconds;
 readonly Action onStreamData;
 readonly Action<string> onText;
 readonly HttpClient client; readonly Uri endpoint; readonly string model;
 public LocalLanguageModel(HttpClient client,Uri endpoint,string model,Action onStreamData=null,Action<string> onText=null,Func<int> tokenBudget=null,int cooldownMilliseconds=0){this.client=client;this.endpoint=endpoint;this.model=model;this.onStreamData=onStreamData;this.onText=onText;this.tokenBudget=tokenBudget;this.cooldownMilliseconds=Math.Max(0,cooldownMilliseconds);}
 static string PartialText(string json){
 // Read only the top-level Text string, never expose JSON metadata or incomplete escapes.
 using var input=new StringReader(json);
 using var reader=new JsonTextReader(input);
 try{while(reader.Read()){
 if(reader.Depth==1&&reader.TokenType==JsonToken.PropertyName&&string.Equals((string)reader.Value,"Text",StringComparison.OrdinalIgnoreCase)){
 if(reader.Read()&&reader.TokenType==JsonToken.String)return (string)reader.Value;
 break;
 }
 }}catch(JsonReaderException){}
 var match=System.Text.RegularExpressions.Regex.Match(json,@"^\s*\{\s*""Text""\s*:\s*""",System.Text.RegularExpressions.RegexOptions.IgnoreCase);
 if(!match.Success)return null;
 var result=new StringBuilder();
 for(int i=match.Length;i<json.Length;i++){
 char ch=json[i];if(ch=='"')break;
 if(ch!='\\'){result.Append(ch);continue;}
 if(++i>=json.Length)break;
 char e=json[i];
 if(e=='u'){if(i+4>=json.Length)break;if(!ushort.TryParse(json.Substring(i+1,4),System.Globalization.NumberStyles.HexNumber,null,out var code))break;result.Append((char)code);i+=4;}
 else if(e=='n')result.Append('\n');else if(e=='r')result.Append('\r');else if(e=='t')result.Append('\t');else if(e=='"'||e=='\\'||e=='/')result.Append(e);
 }
 return result.ToString();
 }
 public async Task<GeneratedDialogue> GenerateAsync(DialoguePrompt prompt,CancellationToken ct){
 await inferenceGate.WaitAsync(ct);
 try{return await GenerateCoreAsync(prompt,ct);}
 finally{try{if(cooldownMilliseconds>0)await Task.Delay(cooldownMilliseconds,ct);}finally{inferenceGate.Release();}}
 }
 async Task<GeneratedDialogue> GenerateCoreAsync(DialoguePrompt prompt,CancellationToken ct){
 if(!endpoint.IsLoopback)throw new InvalidOperationException("Local endpoint required.");
 int tokens=Math.Min(prompt.MaxTokens,Math.Max(32,tokenBudget?.Invoke()??prompt.MaxTokens));
 var body=JsonConvert.SerializeObject(new {model,stream=true,max_tokens=tokens,messages=new[]{new{role="system",content=prompt.Instructions},new{role="user",content=prompt.Context}},response_format=new{type="json_object"}});
 using var request=new HttpRequestMessage(HttpMethod.Post,endpoint){Content=new StringContent(body,Encoding.UTF8,"application/json")};
 using var response=await client.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,ct);
 response.EnsureSuccessStatusCode();
 using var stream=await response.Content.ReadAsStreamAsync();
 using var reader=new StreamReader(stream);
 using var cancel=ct.Register(()=>stream.Dispose());
 var content=new StringBuilder();
 var previewClock=System.Diagnostics.Stopwatch.StartNew();
 string lastPreview=null;
 void PublishPreview(){if(onText==null)return;var preview=PartialText(content.ToString());if(!string.Equals(preview,lastPreview,StringComparison.Ordinal)){lastPreview=preview;onText(preview);}}
 try {
 while(true){
 ct.ThrowIfCancellationRequested();
 var line=await reader.ReadLineAsync();
 if(line==null)break;
 if(!line.StartsWith("data:",StringComparison.Ordinal))continue;
 var data=line.Substring(5).Trim();
 if(data=="[DONE]")break;
 var json=JObject.Parse(data);
 var delta=(string)json.SelectToken("choices[0].delta.content");
 if(!string.IsNullOrEmpty(delta)){content.Append(delta);onStreamData?.Invoke();if(onText!=null&&previewClock.ElapsedMilliseconds>=50){PublishPreview();previewClock.Restart();}}
 }
 }catch(Exception) when(ct.IsCancellationRequested){throw new OperationCanceledException(ct);}
 ct.ThrowIfCancellationRequested();
 PublishPreview();
 return JsonConvert.DeserializeObject<GeneratedDialogue>(content.ToString());
 }
}}
