using System.Net.Http.Json;
using System.Text.Json;
namespace Covenant.Dialogue;
// Explicitly configured local inference server implementing OpenAI chat completions.
public sealed class LocalLanguageModel(HttpClient client,Uri endpoint,string model):ILanguageModel
{
    public async Task<GeneratedDialogue> GenerateAsync(DialoguePrompt prompt,CancellationToken cancellationToken)
    {
        if(!endpoint.IsLoopback) throw new InvalidOperationException("Local endpoint required.");
        using var response=await client.PostAsJsonAsync(endpoint,new { model,stream=false,max_tokens=256,
            messages=new[]{new {role="system",content=prompt.Instructions},new {role="user",content=prompt.Context}},
            response_format=new {type="json_object"} },cancellationToken);
        response.EnsureSuccessStatusCode();
        using var json=JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        var content=json.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString();
        return JsonSerializer.Deserialize<GeneratedDialogue>(content??"",new JsonSerializerOptions{PropertyNameCaseInsensitive=true})
            ??throw new InvalidDataException("Empty model output.");
    }
}
