using UnityEngine;
namespace Covenant.Animation {
 public sealed class LipMotion:MonoBehaviour {
 [SerializeField] AudioSource voice;[SerializeField] FacialPose face;[SerializeField] string jawChannel="jaw";[SerializeField] float gain=12;readonly float[] samples=new float[256];
 void Update(){if(face==null)return;float rms=0;if(voice!=null&&voice.isPlaying){voice.GetOutputData(samples,0);foreach(float s in samples)rms+=s*s;rms=Mathf.Sqrt(rms/samples.Length);}face.Set(jawChannel,Mathf.Clamp01(rms*gain));}
 void OnDisable(){if(face!=null)face.Set(jawChannel,0);}
 }
}