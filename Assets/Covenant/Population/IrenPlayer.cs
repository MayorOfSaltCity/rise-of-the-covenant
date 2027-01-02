using UnityEngine;
using Covenant.Core;
using Covenant.Characters;
using Covenant.Characters.Actions;
using Covenant.Combat;
using Covenant.Persistence;
public sealed class IrenPlayer:MonoBehaviour,ISaveParticipant {
 PopulationMember member; PopulationAnimationLibrary library; CharacterMotion motion; CharacterActions actions; Combatant combat; PlayerMotionInput input; CharacterController motor; WorldSaveService save;
 OrbitCamera orbit;
 void OnEnable(){var actor=GetComponent<Covenant.Runtime.TerrainFootprintActor>();if(actor==null)actor=gameObject.AddComponent<Covenant.Runtime.TerrainFootprintActor>();actor.IsPlayer=true;}
 void OnDisable(){var actor=GetComponent<Covenant.Runtime.TerrainFootprintActor>();if(actor!=null)actor.IsPlayer=false;}
 string healthLabel,staminaLabel,needsLabel;
 int hudHealth=-1,hudStamina=-1,hudHunger=-1,hudThirst=-1;
 void RefreshHudLabels(){var condition=actions.Condition;int h=Mathf.RoundToInt(condition.Health),s=Mathf.RoundToInt(condition.Stamina),hu=Mathf.RoundToInt(condition.Hunger),t=Mathf.RoundToInt(condition.Thirst);
 if(h!=hudHealth||healthLabel==null){hudHealth=h;healthLabel="Health  "+h+"/100";}
 if(s!=hudStamina||staminaLabel==null){hudStamina=s;staminaLabel="Stamina  "+s+"/100";}
 if(hu!=hudHunger||t!=hudThirst||needsLabel==null){hudHunger=hu;hudThirst=t;needsLabel="Hunger "+hu+"   Thirst "+t;}}
 readonly PopulationAnimationDriver animationDriver=new PopulationAnimationDriver();
 public string SaveKey=>"player:CH001";
 [System.Serializable] sealed class State {public Vector3 Position;public Quaternion Rotation;public float Health,Stamina,Hunger,Thirst,Fatigue;}
 public void Configure(PopulationMember source,PopulationAnimationLibrary clips){member=source;library=clips;}
 void Start(){gameObject.tag="Player";motor=GetComponent<CharacterController>();if(motor==null)motor=gameObject.AddComponent<CharacterController>();motor.height=1.8f;motor.radius=.3f;motor.center=Vector3.up*.9f;
 input=GetComponent<PlayerMotionInput>();if(input==null)input=gameObject.AddComponent<PlayerMotionInput>();motion=GetComponent<CharacterMotion>();if(motion==null)motion=gameObject.AddComponent<CharacterMotion>();motion.SetSource(input);
 actions=GetComponent<CharacterActions>();if(actions==null)actions=gameObject.AddComponent<CharacterActions>();combat=GetComponent<Combatant>();if(combat==null)combat=gameObject.AddComponent<Combatant>();if(combat.Actions==null)combat.ConfigurePopulation(actions,CombatRank.Civilian,"CH001");
 if(GetComponent<IrenInteraction>()==null)gameObject.AddComponent<IrenInteraction>();
 if(GetComponent<IrenMinimap>()==null)gameObject.AddComponent<IrenMinimap>();
 Covenant.Runtime.TerrainGrounding.PlaceActor(transform,transform.position,transform.rotation);
 save=WorldSaveService.Instance;save?.Register(this);}
 void LateUpdate(){if(motion==null)return;var life=GameLifecycle.Instance;bool moving=life!=null&&life.Modes.AcceptsMovement;
 if(member!=null&&animationDriver.Ensure(member.HumanoidAnimator,library,member.Sheet,1,member.AvatarRevision))animationDriver.Tick(moving?Vector3.ProjectOnPlane(motion.Velocity,Vector3.up).magnitude:0,PopulationMotionTask.None,Time.deltaTime);
 if(!moving)return;
 var camera=Camera.main;if(camera!=null&&(orbit==null||orbit.gameObject!=camera.gameObject)){orbit=camera.GetComponent<OrbitCamera>();if(orbit==null)orbit=camera.gameObject.AddComponent<OrbitCamera>();orbit.SetTarget(transform);if(camera.GetComponent<UnderwaterCamera>()==null)camera.gameObject.AddComponent<UnderwaterCamera>();motion.SetMovementReference(camera.transform);}
 if(!actions.Condition.Conscious)life.Enter(GameMode.Death);}
 void OnGUI(){if(actions==null||GameLifecycle.Instance==null||!GameLifecycle.Instance.Modes.AcceptsMovement)return;RefreshHudLabels();var old=GUI.matrix;float s=Mathf.Min(Screen.width/960f,Screen.height/540f);GUI.matrix=Matrix4x4.TRS(new Vector3((Screen.width-960*s)/2,(Screen.height-540*s)/2,0),Quaternion.identity,new Vector3(s,s,1));GUILayout.BeginArea(new Rect(12,132,260,126),GUI.skin.box);GUILayout.Label("IREN");Bar(healthLabel,actions.Condition.Health,new Color(.7f,.15f,.15f));Bar(staminaLabel,actions.Condition.Stamina,new Color(.25f,.65f,.3f));GUILayout.Label(needsLabel);GUILayout.EndArea();GUI.matrix=old;}
 void Bar(string label,float value,Color color){GUILayout.Label(label);var rect=GUILayoutUtility.GetRect(230,10);if(Event.current.type!=EventType.Repaint)return;GUI.Box(rect,"");var old=GUI.color;GUI.color=color;GUI.DrawTexture(new Rect(rect.x,rect.y,rect.width*Mathf.Clamp01(value/100),rect.height),Texture2D.whiteTexture);GUI.color=old;}
 public string Capture(){var c=actions.Condition;return JsonUtility.ToJson(new State{Position=transform.position,Rotation=transform.rotation,Health=c.Health,Stamina=c.Stamina,Hunger=c.Hunger,Thirst=c.Thirst,Fatigue=c.Fatigue});}
 public void Validate(string payload){var s=JsonUtility.FromJson<State>(payload);if(s==null)throw new System.ArgumentException("Invalid Iren state");foreach(var v in new[]{s.Health,s.Stamina,s.Hunger,s.Thirst,s.Fatigue})if(float.IsNaN(v)||v<0||v>100)throw new System.ArgumentException("Invalid condition");foreach(var v in new[]{s.Position.x,s.Position.y,s.Position.z,s.Rotation.x,s.Rotation.y,s.Rotation.z,s.Rotation.w})if(float.IsNaN(v)||float.IsInfinity(v))throw new System.ArgumentException("Invalid transform");}
 public void Restore(string payload){Validate(payload);var s=JsonUtility.FromJson<State>(payload);motor.enabled=false;Covenant.Runtime.TerrainGrounding.PlaceActor(transform,s.Position,s.Rotation);motor.enabled=true;actions.Condition.Restore(s.Health,s.Stamina,s.Hunger,s.Thirst,s.Fatigue);}
 void OnDestroy(){animationDriver.Dispose();save?.Unregister(this);}
}
