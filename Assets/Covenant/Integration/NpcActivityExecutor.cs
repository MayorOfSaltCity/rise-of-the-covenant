using UnityEngine;
using Covenant.Characters.Actions;
namespace Covenant.Integration {
 public sealed class NpcActivityExecutor:MonoBehaviour,INpcActivityExecutor,INpcActivityTick {
 [SerializeField] CharacterActions actions;
 [SerializeField] MonoBehaviour food,water,work; [SerializeField] NpcSocial social; float next;
 public void Begin(NpcActivity activity){if(actions==null)return;switch(activity){case NpcActivity.Rest:actions.Rest(false);break;case NpcActivity.Sleep:actions.Rest(true);break;case NpcActivity.Work:if(work!=null)actions.Interact(work);break;}}
 public void Tick(NpcActivity activity){if(actions==null||Time.time<next)return;next=Time.time+3;switch(activity){case NpcActivity.Eat:if(actions.Condition.Hunger>20)actions.Consume(food,false,2);break;case NpcActivity.Drink:if(actions.Condition.Thirst>20)actions.Consume(water,true,1);break;case NpcActivity.Socialise:social?.Seek();break;}} public void End(NpcActivity activity){if(activity==NpcActivity.Socialise)social?.Stop();if(actions!=null&&(activity==NpcActivity.Eat||activity==NpcActivity.Drink))actions.CancelConsumption();if(actions!=null&&(activity==NpcActivity.Rest||activity==NpcActivity.Sleep))actions.Cancel();}
 }
}