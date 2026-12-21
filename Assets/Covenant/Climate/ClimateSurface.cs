using UnityEngine;
namespace Covenant.Climate {
 public sealed class ClimateSurface:MonoBehaviour {
 [SerializeField] ClimateDirector climate;[SerializeField] Renderer[] surfaces;[SerializeField,Min(0)]float accumulation=.03f,drying=.01f;
 [SerializeField] string wetnessProperty="_Wetness",snowProperty="_SnowAmount";
 MaterialPropertyBlock block;public float Wetness{get;private set;}public float Snow{get;private set;}
 void Update(){if(climate==null)return;var w=climate.Current;float dt=Time.deltaTime;Wetness=Mathf.Clamp01(Wetness+dt*(w.Precipitation==Precipitation.Rain?w.Intensity*accumulation:-drying));Snow=Mathf.Clamp01(Snow+dt*(w.Precipitation==Precipitation.Snow?w.Intensity*accumulation:w.Temperature>0?-drying:0));if(block==null)block=new MaterialPropertyBlock();foreach(var r in surfaces??System.Array.Empty<Renderer>()){if(r==null)continue;r.GetPropertyBlock(block);block.SetFloat(wetnessProperty,Wetness);block.SetFloat(snowProperty,Snow);r.SetPropertyBlock(block);}}
 }
}