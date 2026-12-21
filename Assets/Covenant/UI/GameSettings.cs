using UnityEngine;
namespace Covenant.UI {
 public sealed class GameSettings {
  const string VolumeKey="covenant.volume",QualityKey="covenant.quality",FullscreenKey="covenant.fullscreen";
  public float Volume {get;private set;}=1;
  public int Quality {get;private set;}
  public bool Fullscreen {get;private set;}
  public void Load(){Volume=Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey,1));Quality=Mathf.Clamp(PlayerPrefs.GetInt(QualityKey,QualitySettings.GetQualityLevel()),0,Mathf.Max(0,QualitySettings.names.Length-1));Fullscreen=PlayerPrefs.GetInt(FullscreenKey,Screen.fullScreen?1:0)!=0;Apply();}
  public void Set(float volume,int quality,bool fullscreen){Volume=Mathf.Clamp01(volume);Quality=Mathf.Clamp(quality,0,Mathf.Max(0,QualitySettings.names.Length-1));Fullscreen=fullscreen;Apply();PlayerPrefs.SetFloat(VolumeKey,Volume);PlayerPrefs.SetInt(QualityKey,Quality);PlayerPrefs.SetInt(FullscreenKey,Fullscreen?1:0);PlayerPrefs.Save();}
  void Apply(){AudioListener.volume=Volume;if(QualitySettings.names.Length>0)QualitySettings.SetQualityLevel(Quality);Screen.fullScreen=Fullscreen;}
 }
}