using System;
using UnityEngine;
namespace Covenant.Cinematics {
 [Serializable] public sealed class VisemeCue {public float Seconds;public string Shape;[Range(0,100)] public float Weight=100;}
 public sealed class CinematicLipSync:MonoBehaviour {
 [SerializeField] SkinnedMeshRenderer mesh;[SerializeField] AudioSource voice;
 VisemeCue[] cues;int[] indices;int current=-1;bool active;
 public void Begin(AudioClip clip,VisemeCue[] timeline){Stop();if(mesh==null||mesh.sharedMesh==null||voice==null||clip==null||timeline==null)return;cues=(VisemeCue[])timeline.Clone();Array.Sort(cues,(a,b)=>a.Seconds.CompareTo(b.Seconds));indices=new int[cues.Length];for(int i=0;i<cues.Length;i++)indices[i]=mesh.sharedMesh.GetBlendShapeIndex(cues[i].Shape);voice.clip=clip;voice.Play();active=true;}
 void LateUpdate(){if(!active)return;if(Time.timeScale==0){if(voice.isPlaying)voice.Pause();return;}if(!voice.isPlaying){if(voice.time>0&&voice.time<voice.clip.length){voice.UnPause();}else{Stop();return;}}float time=voice.time;int next=-1;for(int i=0;i<cues.Length&&cues[i].Seconds<=time;i++)next=i;if(next==current)return;if(current>=0&&indices[current]>=0)mesh.SetBlendShapeWeight(indices[current],0);current=next;if(current>=0&&indices[current]>=0)mesh.SetBlendShapeWeight(indices[current],cues[current].Weight);}
 public void Stop(){if(current>=0&&mesh!=null&&indices[current]>=0)mesh.SetBlendShapeWeight(indices[current],0);current=-1;active=false;if(voice!=null)voice.Stop();}
 void OnDisable(){Stop();}
 }
}