using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using Covenant.Dialogue;
namespace Covenant.Integration {
 public interface ICinematicDialogueRequestSource {DialogueRequest Build(string cue);}
 public sealed class CinematicDialogueBridge:MonoBehaviour {
 [SerializeField] MonoBehaviour requestSource;
 [SerializeField] Covenant.Factions.FactionDialogueContext politicalContext;
 [SerializeField] string questNpcId;[SerializeField] Covenant.Quests.QuestEventBridge quests;
 DialogueEngine engine;ConversationSession session;CancellationTokenSource pending;
 public string Subtitle{get;private set;} public bool Busy{get;private set;} public string Error{get;private set;}
 public void Bind(DialogueEngine value){Cancel();engine=value;session=new ConversationSession();}
 public async void Speak(string cue){Cancel();if(engine==null||!(requestSource is ICinematicDialogueRequestSource source))return;var token=new CancellationTokenSource();pending=token;Busy=true;Error=null;try{var request=source.Build(cue);if(politicalContext!=null)request=request with {PoliticalContext=politicalContext.Context()};var response=await engine.SpeakAsync(request,session,token.Token);if(pending==token&&!token.IsCancellationRequested){Subtitle=response.Silence?null:response.Text;if(!response.Silence&&!string.IsNullOrEmpty(questNpcId))(quests!=null?quests:Covenant.Quests.QuestEventBridge.Instance)?.Talked(Guid.NewGuid().ToString(),questNpcId);}}catch(OperationCanceledException){}catch(Exception ex){if(pending==token)Error=ex.Message;}finally{if(pending==token){pending=null;Busy=false;}token.Dispose();}}
 public void Cancel(){var old=pending;pending=null;old?.Cancel();Busy=false;Subtitle=null;}
 void OnDisable(){Cancel();}
 }
}