using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
namespace Covenant.Cinematics {
 [Serializable] public sealed class CueBinding {public string Id;public UnityEvent Action;}
 public sealed class CinematicContext:MonoBehaviour,ICinematicContext {
 [SerializeField] CueBinding[] cues;[SerializeField] UnityEvent restore;
 [SerializeField] CinematicWorldConditions world; readonly Dictionary<string,bool> conditions=new Dictionary<string,bool>();
 public void SetCondition(string id,bool value){conditions[id]=value;}
 public bool Check(string condition){if(world!=null&&world.TryCheck(condition,out var result))return result;return conditions.TryGetValue(condition,out var value)&&value;}
 public void Execute(string cue){foreach(var binding in cues??Array.Empty<CueBinding>())if(binding!=null&&binding.Id==cue)binding.Action?.Invoke();}
 public void Restore()=>restore?.Invoke();
 }
}