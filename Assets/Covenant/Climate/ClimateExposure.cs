using UnityEngine;
using Covenant.Characters;
using Covenant.Characters.Actions;
namespace Covenant.Climate {
 public sealed class ClimateExposure:MonoBehaviour {
 [SerializeField] ClimateDirector climate;[SerializeField] CharacterActions actor;[SerializeField] CharacterMotion motion;
 [SerializeField,Range(0,1)]float shelter,insulation;
 [SerializeField,Min(0)]float coldThreshold=5,heatThreshold=32,damageRate=.05f;
 public void SetProtection(float covered,float clothing){shelter=Mathf.Clamp01(covered);insulation=Mathf.Clamp01(clothing);}
 void Update(){if(climate==null||actor==null||!actor.Condition.Conscious)return;var w=climate.Current;float exposure=1-shelter;float cold=Mathf.Max(0,coldThreshold-w.Temperature)*(1-insulation)*exposure;float heat=Mathf.Max(0,w.Temperature-heatThreshold)*exposure;float dt=Time.deltaTime;actor.Condition.Advance(dt,0,heat*.01f,cold*.005f,-(cold+heat)*.01f);actor.Condition.Damage(dt*damageRate*Mathf.Max(0,cold+heat-15));if(motion!=null)motion.SetEnvironmentSpeed(Mathf.Clamp(1-w.Intensity*exposure*.25f-(cold+heat)*.005f,.5f,1));}
 void OnDisable(){if(motion!=null)motion.SetEnvironmentSpeed(1);}
 }
}