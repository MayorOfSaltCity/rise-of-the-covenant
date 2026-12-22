using UnityEngine;
using System;
namespace Covenant.Performance {
 public sealed class ApplicationLifecycle:MonoBehaviour {
 public bool Paused{get;private set;} public event Action<bool> Changed;
 void OnApplicationPause(bool paused){if(Paused==paused)return;Paused=paused;Changed?.Invoke(paused);}
 }
}