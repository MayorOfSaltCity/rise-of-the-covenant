using UnityEngine;
namespace Covenant.Characters {
 public readonly struct MotionIntent {
  public readonly Vector2 Move; public readonly bool Run,Sprint,Jump;
  public MotionIntent(Vector2 move,bool run,bool sprint,bool jump){Move=Vector2.ClampMagnitude(move,1);Run=run;Sprint=sprint;Jump=jump;}
 }
 public interface IMotionSource { MotionIntent ReadMotion(); }
 public enum Locomotion { Idle, Walk, Run, Sprint, Jump, Fall }
 [RequireComponent(typeof(CharacterController))]
 public sealed class CharacterMotion:MonoBehaviour {
  [SerializeField] MonoBehaviour intentSource;
  [SerializeField] Transform movementReference;
  [SerializeField,Min(0)] float walkSpeed=2,runSpeed=4,sprintSpeed=6,jumpHeight=1.2f,gravity=20,turnSpeed=540;
  float environmentSpeed=1;public void SetEnvironmentSpeed(float value){environmentSpeed=Mathf.Clamp01(value);}
 CharacterController motor;float vertical;bool jumpHeld;
  public Locomotion State {get;private set;}
  public Vector3 Velocity {get;private set;}
  public bool Grounded=>motor!=null&&motor.isGrounded;
  void Awake(){motor=GetComponent<CharacterController>();}
  public void SetMovementReference(Transform reference){movementReference=reference;}
  public void SetSource(MonoBehaviour source){intentSource=source;}
  void Update(){var source=intentSource as IMotionSource;if(source!=null)Step(source.ReadMotion(),Time.deltaTime);}
  public void Step(MotionIntent input,float dt){
   if(dt<=0||motor==null)return;
   var forward=movementReference==null?Vector3.forward:Vector3.ProjectOnPlane(movementReference.forward,Vector3.up).normalized;
   if(forward.sqrMagnitude<.001f)forward=Vector3.forward;
   var right=Vector3.Cross(Vector3.up,forward);
   var direction=forward*input.Move.y+right*input.Move.x;
   float speed=input.Sprint?sprintSpeed:input.Run?runSpeed:walkSpeed;
   speed*=environmentSpeed;
   bool grounded=motor.isGrounded;
   if(grounded&&vertical<0)vertical=-2;
   if(grounded&&input.Jump&&!jumpHeld)vertical=Mathf.Sqrt(2*gravity*jumpHeight);
   jumpHeld=input.Jump;vertical-=gravity*dt;
   if(direction.sqrMagnitude>.001f)transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(direction),turnSpeed*dt);
   var before=transform.position;
   var flags=motor.Move((direction*speed+Vector3.up*vertical)*dt);
   if((flags&CollisionFlags.Above)!=0&&vertical>0)vertical=0;
   if((flags&CollisionFlags.Below)!=0&&vertical<0)vertical=-2;
   Velocity=(transform.position-before)/dt;
   State=!motor.isGrounded?(vertical>0?Locomotion.Jump:Locomotion.Fall):direction.sqrMagnitude<.001f?Locomotion.Idle:input.Sprint?Locomotion.Sprint:input.Run?Locomotion.Run:Locomotion.Walk;
  }
 }
}