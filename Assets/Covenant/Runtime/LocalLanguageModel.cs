using System;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
namespace Covenant.Dialogue {
public sealed class LocalLanguageModel : ILanguageModel {
 readonly HttpClient client; readonly Uri endpoint; readonly string model;
 public LocalLanguageModel(HttpClient client,Uri endpoint,string model){this.client=client;this.endpoint=endpoint;this.model=model;}
 public async Task<GeneratedDialogue> GenerateAsync(DialoguePrompt prompt,CancellationToken ct){
 if(!endpoint.IsLoopback)throw new InvalidOperationException("Local endpoint required.");
 var body=JsonConvert.SerializeObject(new {model,stream=false,max_tokens=prompt.MaxTokens,messages=new[]{new{role="system",content=prompt.Instructions},new{role="user",content=prompt.Context}},response_format=new{type="json_object"}});
 using var response=await client.PostAsync(endpoint,new StringContent(body,Encoding.UTF8,"application/json"),ct);
 response.EnsureSuccessStatusCode();
 var json=JObject.Parse(await response.Content.ReadAsStringAsync());
 return JsonConvert.DeserializeObject<GeneratedDialogue>((string)json["choices"][0]["message"]["content"]);
 }
}}
