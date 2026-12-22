using UnityEngine;
using UnityEngine.Audio;
namespace Covenant.Audio {
 public sealed class DialogueAudio:MonoBehaviour {
 [SerializeField] AudioSource voice;[SerializeField] AudioMixer mixer;[SerializeField] string duckParameter="DialogueDuck";[SerializeField] float duckDb=-12;
 float current;
 public void Speak(AudioClip clip){if(voice==null)return;voice.Stop();voice.clip=clip;if(clip!=null)voice.Play();}
 public void Stop(){if(voice!=null)voice.Stop();}
 void Update(){current=Mathf.MoveTowards(current,voice!=null&&voice.isPlaying?duckDb:0,60*Time.unscaledDeltaTime);if(mixer!=null)mixer.SetFloat(duckParameter,current);}
 void OnDisable(){Stop();if(mixer!=null)mixer.SetFloat(duckParameter,0);}
 }
}