using UnityEngine;
namespace Covenant.Climate {
 public sealed class ClimatePresentation:MonoBehaviour {
 [SerializeField] ClimateDirector climate;[SerializeField] Light sun;[SerializeField] ParticleSystem rain,snow;[SerializeField] WindZone wind;
 [SerializeField] Gradient sunlight;[SerializeField] AnimationCurve daylight=AnimationCurve.Linear(0,0,1,1);
 [SerializeField,Min(0)]float maxParticles=300;
 void OnEnable(){if(climate!=null)climate.Updated+=Apply;}
 void OnDisable(){if(climate!=null)climate.Updated-=Apply;Set(rain,0);Set(snow,0);}
 void Apply(WeatherState w){if(sun!=null){sun.transform.rotation=Quaternion.Euler(w.Hour*15-90,170,0);float t=Mathf.Clamp01(Mathf.Sin((w.Hour-6)*Mathf.PI/12));sun.intensity=Mathf.Max(0,daylight.Evaluate(t))*(1-w.CloudCover*.65f);if(sunlight!=null)sun.color=sunlight.Evaluate(w.Hour/24);}
 Set(rain,w.Precipitation==Precipitation.Rain?w.Intensity:0);Set(snow,w.Precipitation==Precipitation.Snow?w.Intensity:0);if(wind!=null){wind.windMain=w.WindSpeed;wind.transform.rotation=Quaternion.Euler(0,w.WindDirection,0);}}
 void Set(ParticleSystem system,float intensity){if(system==null)return;var emission=system.emission;emission.rateOverTime=maxParticles*intensity;if(intensity>0&&!system.isPlaying)system.Play();else if(intensity<=0&&system.isPlaying)system.Stop(true,ParticleSystemStopBehavior.StopEmitting);}
 }
}