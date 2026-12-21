using System;
using UnityEngine;
using Covenant.WorldMemory;
namespace Covenant.Integration {
 [Serializable] public sealed class NpcRelationship {public string Identity;[Range(0,1)]public float Attachment,Trust;}
 [RequireComponent(typeof(NpcIdentity))]
 public sealed class NpcRegistration:MonoBehaviour {
 [SerializeField] NpcWorldHost host;[SerializeField] NpcRelationship[] relationships;
 NpcIdentity npc;bool registered;
 void Start(){Register();}
 void OnEnable(){if(npc!=null)Register();}
 void Register(){if(registered||host==null)return;npc=GetComponent<NpcIdentity>();var input=relationships??Array.Empty<NpcRelationship>();var links=new Relationship[input.Length];for(int i=0;i<input.Length;i++)links[i]=new Relationship(input[i].Identity,input[i].Attachment,input[i].Trust);registered=host.Register(npc,links);}
 void OnDisable(){if(registered&&host!=null)host.Unregister(npc);registered=false;}
 }
}