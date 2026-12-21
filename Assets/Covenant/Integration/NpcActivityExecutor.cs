using UnityEngine;
using Covenant.Characters.Actions;
namespace Covenant.Integration {
 public sealed class NpcActivityExecutor:MonoBehaviour,INpcActivityExecutor {
 [SerializeField] CharacterActions actions;
 [SerializeField] MonoBehaviour food,water,work;
 public void Begin(NpcActivity activity){if(actions==null)return;switch(activity){case NpcActivity.Rest:actions.Rest(false);break;case NpcActivity.Sleep:actions.Rest(true);break;case NpcActivity.Work:if(work!=null)actions.Interact(work);break;}}
 public void End(NpcActivity activity){if(actions!=null&&(activity==NpcActivity.Rest||activity==NpcActivity.Sleep))actions.Cancel();}
 }
}