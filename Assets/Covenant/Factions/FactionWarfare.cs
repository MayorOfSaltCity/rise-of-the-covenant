using UnityEngine;
using Covenant.Quests;
using Covenant.Persistence;
namespace Covenant.Factions {
 public sealed class FactionWarfare:MonoBehaviour,ISaveParticipant {
 [System.Serializable]public sealed class Front {public string Territory,Attacker;[Range(0,1)]public float CaptureChance=.1f;}
 [SerializeField] FactionDirector director;[SerializeField] MonoBehaviour clockSource;[SerializeField] Front[] fronts;[SerializeField,Min(1)]float intervalHours=24;[SerializeField]int seed=42;
 long? last;
 [SerializeField] WorldSaveService service;
 public string SaveKey=>"world:warfare";
 void OnEnable(){if(service==null)service=WorldSaveService.Instance;service?.Register(this);}
 void OnDisable(){service?.Unregister(this);}
 public string Capture()=>last.HasValue?last.Value.ToString(System.Globalization.CultureInfo.InvariantCulture):"unset";
 public void Validate(string payload){if(payload!="unset"&&(!long.TryParse(payload,out var v)||v<0))throw new System.ArgumentException("Invalid warfare tick");}
 public void Restore(string payload){Validate(payload);last=payload=="unset"?(long?)null:long.Parse(payload,System.Globalization.CultureInfo.InvariantCulture);}
 void Update(){if(director==null||!(clockSource is IQuestClock clock))return;long tick=(long)(clock.WorldSeconds/(Mathf.Max(1,intervalHours)*3600));if(!last.HasValue||tick<last.Value){last=tick;return;}if(tick==last.Value)return;long end=System.Math.Min(tick,last.Value+32);while(last.Value<end){last=last.Value+1;ResolveTick(last.Value);}}
 void ResolveTick(long tick){foreach(var f in fronts??System.Array.Empty<Front>()){if(f==null||!director.Exists(f.Attacker))continue;var owner=director.Owner(f.Territory);if(string.IsNullOrEmpty(owner)||director.Standing(f.Attacker,owner)>-60)continue;int hash=seed;unchecked{foreach(char c in f.Territory??"")hash=hash*31+c;hash=hash*31+(int)tick;}if(new System.Random(hash).NextDouble()<f.CaptureChance)director.Transfer(f.Territory,f.Attacker);}}
 }
}