using UnityEngine;
namespace Covenant.Factions {
 public sealed class FactionCrime:MonoBehaviour {
 [SerializeField] FactionDirector director;[SerializeField,Min(0)]int assaultPenalty=5,theftPenalty=10,civilianPenalty=30;
 public bool Assault(string eventId,string faction)=>director!=null&&director.Apply("assault:"+eventId,faction,-assaultPenalty);
 public bool Theft(string eventId,string faction)=>director!=null&&director.Apply("theft:"+eventId,faction,-theftPenalty);
 public bool CivilianCasualty(string eventId,string faction)=>director!=null&&director.Apply("civilian:"+eventId,faction,-civilianPenalty);
 }
}