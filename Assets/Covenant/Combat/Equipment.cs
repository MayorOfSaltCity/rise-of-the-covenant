using UnityEngine;
namespace Covenant.Combat {
 [CreateAssetMenu(menuName="Covenant/Combat/Attack")]
 public sealed class AttackDefinition:ScriptableObject {
 [Min(0)] public float Damage=10,Stamina=5,Windup=.2f,Recovery=.4f,Reach=1.5f,Radius=.5f;
 [Range(0,1)] public float Penetration;
 public string AnimationTrigger;
 }
 [CreateAssetMenu(menuName="Covenant/Combat/Weapon")]
 public sealed class WeaponDefinition:ScriptableObject {public AttackDefinition Light,Heavy;public AttackDefinition[] Chain;}
 [CreateAssetMenu(menuName="Covenant/Combat/Armour")]
 public sealed class ArmourDefinition:ScriptableObject {[Range(0,1)] public float Reduction;}
 }