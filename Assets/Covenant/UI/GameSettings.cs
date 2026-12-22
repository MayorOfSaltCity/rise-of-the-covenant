using UnityEngine;
namespace Covenant.UI {
 public sealed class GameSettings {
  public float Volume {get;private set;}=1;
  public int Quality {get;private set;}
  public int FrameRate {get;private set;}=60;
  public void Load(){SetInternal(PlayerPrefs.GetFloat("covenant.volume",1),PlayerPrefs.GetInt("covenant.quality",QualitySettings.GetQualityLevel()),PlayerPrefs.GetInt("covenant.fps",60));}
  public void Set(float volume,int quality,int frameRate){SetInternal(volume,quality,frameRate);PlayerPrefs.SetFloat("covenant.volume",Volume);PlayerPrefs.SetInt("covenant.quality",Quality);PlayerPrefs.SetInt("covenant.fps",FrameRate);PlayerPrefs.Save();}
  void SetInternal(float volume,int quality,int frameRate){Volume=Mathf.Clamp01(volume);Quality=Mathf.Clamp(quality,0,Mathf.Max(0,QualitySettings.names.Length-1));FrameRate=frameRate==30?30:60;AudioListener.volume=Volume;if(QualitySettings.names.Length>0)QualitySettings.SetQualityLevel(Quality);Application.targetFrameRate=FrameRate;}
 }
}