using UnityEngine;
using Covenant.Characters.Actions;
namespace Covenant.Quests {
 public sealed class QuestRegionTrigger:MonoBehaviour {
 [SerializeField] string regionId;[SerializeField] Transform player;[SerializeField] QuestEventBridge bridge;
 void OnTriggerEnter(Collider other){if(player!=null&&(other.transform==player||other.transform.IsChildOf(player))) (bridge!=null?bridge:QuestEventBridge.Instance)?.Visited(System.Guid.NewGuid().ToString(),regionId);}
 }
 public sealed class QuestFlagBinding:MonoBehaviour {
 [SerializeField] QuestJournal journal;[SerializeField] string flag;[SerializeField] Behaviour target;[SerializeField] bool invert;
 void OnEnable(){if(journal==null)journal=QuestJournal.Instance;if(journal!=null){journal.Changed+=Refresh;Refresh();}}
 void OnDisable(){if(journal!=null)journal.Changed-=Refresh;}
 void Refresh(){if(target!=null&&target!=this)target.enabled=journal.HasFlag(flag)!=invert;}
 }
}