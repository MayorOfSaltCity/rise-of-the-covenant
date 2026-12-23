using System;
using System.Threading;
using UnityEngine;
using Covenant.Dialogue;
using Covenant.Characters.Actions;
namespace Covenant.Integration {
 public interface INpcDialogueContext {DialogueRequest Build(NpcIdentity speaker,NpcIdentity listener,string input);bool VerifyDisclosure(DialogueRequest request,GeneratedDialogue response,Guid memory);}
 public sealed class NpcSocial:MonoBehaviour {
 [SerializeField] NpcIdentity identity;[SerializeField] CharacterActions actions;[SerializeField] MonoBehaviour context;[SerializeField] LayerMask neighbours;[SerializeField] float range=2;
 readonly Collider[] buffer=new Collider[16];DialogueEngine engine;CancellationTokenSource pending;NpcSocial partner;public string Speech{get;private set;}
 public void Bind(DialogueEngine value){Stop();engine=value;}
 public void Seek(){if(pending!=null||engine==null||!(context is INpcDialogueContext))return;int count=Physics.OverlapSphereNonAlloc(transform.position,range,buffer,neighbours);for(int i=0;i<count;i++){var other=buffer[i].GetComponentInParent<NpcSocial>();if(other!=null&&other!=this&&other.pending==null&&other.actions!=null&&other.actions.Condition.Conscious){Talk(other);return;}}}
 async void Talk(NpcSocial other){if(actions==null||!actions.Condition.Conscious||!actions.State.TrySpeech(SpeechAction.Speaking))return;if(!other.actions.State.TrySpeech(SpeechAction.Listening)){actions.State.TrySpeech(SpeechAction.Silent);return;}var token=new CancellationTokenSource();pending=other.pending=token;partner=other;other.partner=this;try{var session=new ConversationSession();string input=null;for(int i=0;i<4;i++){var speaker=i%2==0?this:other;var listener=i%2==0?other:this;if(!(speaker.context is INpcDialogueContext provider)||!Valid(other))break;var request=provider.Build(speaker.identity,listener.identity,input);var reply=await engine.SpeakAsync(request,session,token.Token);token.Token.ThrowIfCancellationRequested();if(!Valid(other)||reply.Silence)break;speaker.Speech=reply.Text;input=reply.Text;foreach(var id in reply.Disclosures??Array.Empty<Guid>())if(provider.VerifyDisclosure(request,reply,id))engine.ConfirmDisclosure(request,reply,id,QuestWorldClock.SimulationTimestamp);}}catch(OperationCanceledException){}catch(Exception e){Debug.LogWarning(e.Message,this);}finally{if(pending==token)Clear();if(other!=null&&other.pending==token)other.Clear();token.Dispose();}}
 bool Valid(NpcSocial other)=>other!=null&&isActiveAndEnabled&&other.isActiveAndEnabled&&actions.Condition.Conscious&&other.actions.Condition.Conscious&&Vector3.Distance(transform.position,other.transform.position)<=range;
 void Clear(){pending=null;partner=null;Speech=null;if(actions!=null)actions.State.TrySpeech(SpeechAction.Silent);}
 public void Stop(){pending?.Cancel();}
 void Update(){if(pending!=null&&!Valid(partner))Stop();}
 void OnDisable(){Stop();}
 }
}