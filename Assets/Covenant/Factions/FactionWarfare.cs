using UnityEngine;
using Covenant.Quests;
namespace Covenant.Factions {
 public sealed class FactionWarfare:MonoBehaviour {
 [System.Serializable]public sealed class Front {public string Territory,Attacker;[Range(0,1)]public float CaptureChance=.1f;}
 [SerializeField] FactionDirector director;[SerializeField] MonoBehaviour clockSource;[SerializeField] Front[] fronts;[SerializeField,Min(1)]float intervalHours=24;[SerializeField]int seed=42;
 long? last;
 void Update(){if(director==null||!(clockSource is IQuestClock clock))return;long tick=(long)(clock.WorldSeconds/(Mathf.Max(1,intervalHours)*3600));if(!last.HasValue||tick<last.Value){last=tick;return;}if(tick==last.Value)return;last=tick;foreach(var f in fronts??System.Array.Empty<Front>()){if(f==null||!director.Exists(f.Attacker))continue;var owner=director.Owner(f.Territory);if(string.IsNullOrEmpty(owner)||director.Standing(f.Attacker,owner)>-60)continue;int hash=seed;unchecked{foreach(char c in f.Territory??"")hash=hash*31+c;hash=hash*31+(int)tick;}if(new System.Random(hash).NextDouble()<f.CaptureChance)director.Transfer(f.Territory,f.Attacker);}}
 }
}