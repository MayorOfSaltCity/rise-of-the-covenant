using UnityEngine;
using Covenant.Characters;
namespace Covenant.Combat {
 [RequireComponent(typeof(CharacterController))]
 public sealed class CombatDodge:MonoBehaviour {
 [SerializeField] Combatant actor;
 [SerializeField] CharacterMotion motion;
 [SerializeField,Min(.01f)] float duration=.25f,distance=2,cost=10;
 CharacterController motor;Vector3 direction;float remaining;bool restore;
 public void Configure(Combatant owner,CharacterMotion source){actor=owner;motion=source;}
 void Awake(){motor=GetComponent<CharacterController>();}
 public bool Begin(Vector2 worldDirection){if(remaining>0||actor==null||!actor.Defend(Defence.Dodge,duration,cost))return false;direction=new Vector3(worldDirection.x,0,worldDirection.y).normalized;if(direction.sqrMagnitude<.01f)direction=-transform.forward;remaining=duration;if(motion!=null){restore=motion.enabled;motion.enabled=false;}return true;}
 void Update(){if(remaining<=0)return;if(!actor.Active){Finish();return;}float step=Mathf.Min(remaining,Time.deltaTime);motor.Move(direction*(distance/duration)*step);remaining-=step;if(remaining<=0)Finish();}
 void Finish(){remaining=0;if(motion!=null&&restore)motion.enabled=true;restore=false;}
 void OnDisable(){Finish();}
 }
}