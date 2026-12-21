using UnityEngine;
namespace Covenant.Factions {
 public sealed class FactionRules:MonoBehaviour,Covenant.Combat.CombatTargeting.IHostilityPolicy {
 [SerializeField] FactionDirector director;[SerializeField] string playerFaction="player";
 public bool Hostile(string from,string to){if(from==to||director==null)return false;if(to==playerFaction)return director.Reputation(from)<=-60;if(from==playerFaction)return director.Reputation(to)<=-60;return director.Standing(from,to)<=-60;}
 public bool Access(string faction,int minimum)=>director!=null&&director.Exists(faction)&&director.Reputation(faction)>=minimum;
 public float PriceMultiplier(string faction,bool buying){float r=director==null?0:director.Reputation(faction)/100f;return buying?1-r*.25f:1+r*.25f;}
 public string DialogueDisposition(string faction)=>director==null?"Neutral":director.Tier(faction).ToString();
 }
}