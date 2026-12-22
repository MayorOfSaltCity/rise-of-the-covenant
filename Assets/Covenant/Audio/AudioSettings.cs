using UnityEngine;
using UnityEngine.Audio;
namespace Covenant.Audio {
 public sealed class AudioSettings:MonoBehaviour {
 [SerializeField] AudioMixer mixer;
 void Start(){foreach(var key in new[]{"Master","Music","Effects","Dialogue","Ambience"})Apply(key,PlayerPrefs.GetFloat("audio."+key,1));}
 public void Set(string channel,float volume){if(channel!="Master"&&channel!="Music"&&channel!="Effects"&&channel!="Dialogue"&&channel!="Ambience")return;volume=Mathf.Clamp01(volume);PlayerPrefs.SetFloat("audio."+channel,volume);PlayerPrefs.Save();Apply(channel,volume);}
 void Apply(string key,float value){if(mixer!=null)mixer.SetFloat(key,20*Mathf.Log10(Mathf.Max(.0001f,value)));}
 }
}