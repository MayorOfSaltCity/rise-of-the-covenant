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
 readonly Action onStreamData;
 readonly HttpClient client; readonly Uri endpoint; readonly string model;
 public LocalLanguageModel(HttpClient client,Uri endpoint,string model,Action onStreamData=null){this.client=client;this.endpoint=endpoint;this.model=model;this.onStreamData=onStreamData;}
 public async Task<GeneratedDialogue> GenerateAsync(DialoguePrompt prompt,CancellationToken ct){
 if(!endpoint.IsLoopback)throw new InvalidOperationException("Local endpoint required.");
 var body=JsonConvert.SerializeObject(new {model,stream=true,max_tokens=prompt.MaxTokens,messages=new[]{new{role="system",content=prompt.Instructions},new{role="user",content=prompt.Context}},response_format=new{type="json_object"}});
 using var request=new HttpRequestMessage(HttpMethod.Post,endpoint){Content=new StringContent(body,Encoding.UTF8,"application/json")};
 using var response=await client.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,ct);
 response.EnsureSuccessStatusCode();
 using var stream=await response.Content.ReadAsStreamAsync();
 using var reader=new StreamReader(stream);
 using var cancel=ct.Register(()=>stream.Dispose());
 var content=new StringBuilder();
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
 if(!string.IsNullOrEmpty(delta)){content.Append(delta);onStreamData?.Invoke();}
 }
 }catch(Exception) when(ct.IsCancellationRequested){throw new OperationCanceledException(ct);}
 ct.ThrowIfCancellationRequested();
 return JsonConvert.DeserializeObject<GeneratedDialogue>(content.ToString());
 }
}}
