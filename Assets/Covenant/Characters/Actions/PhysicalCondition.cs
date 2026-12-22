using System;
using UnityEngine;
namespace Covenant.Characters.Actions {
 [Serializable] public sealed class PhysicalCondition {
  [SerializeField,Range(0,100)] float health=100,stamina=100,hunger,thirst,fatigue;
  public float Health=>health;public float Stamina=>stamina;public float Hunger=>hunger;public float Thirst=>thirst;public float Fatigue=>fatigue;
  public bool Conscious=>health>0;
  static float Bound(float v)=>Mathf.Clamp(v,0,100);
  public void Advance(float seconds,float hungerRate,float thirstRate,float fatigueRate,float staminaRate){
   if(seconds<=0||!Conscious)return;
   hunger=Bound(hunger+seconds*hungerRate);thirst=Bound(thirst+seconds*thirstRate);fatigue=Bound(fatigue+seconds*fatigueRate);stamina=Bound(stamina+seconds*staminaRate);
  }
  public bool Spend(float amount){if(amount<0||float.IsNaN(amount)||float.IsInfinity(amount)||amount>stamina||!Conscious)return false;stamina-=amount;return true;}
  public void Nourish(float food,float water){if(!Conscious)return;hunger=Bound(hunger-Mathf.Max(0,food));thirst=Bound(thirst-Mathf.Max(0,water));}
  public void Rest(float amount){if(!Conscious)return;fatigue=Bound(fatigue-Mathf.Max(0,amount));stamina=Bound(stamina+Mathf.Max(0,amount));}
  public void Restore(float h,float s,float food,float water,float tired){health=Bound(h);stamina=Bound(s);hunger=Bound(food);thirst=Bound(water);fatigue=Bound(tired);}
 public void Damage(float amount){health=Bound(health-Mathf.Max(0,amount));}
 }
}