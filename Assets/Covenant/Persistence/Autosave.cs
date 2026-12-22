using UnityEngine;
using Covenant.Core;
namespace Covenant.Persistence {
 public sealed class Autosave:MonoBehaviour {
 [SerializeField] WorldSaveService service;[SerializeField,Min(30)]float interval=180;float elapsed;
 bool Safe=>GameLifecycle.Instance!=null&&GameLifecycle.Instance.Modes.Current==GameMode.Exploration;
 void Update(){if(!Safe)return;elapsed+=Time.deltaTime;if(elapsed>=interval){elapsed=0;service?.Save("autosave");}}
 void OnApplicationPause(bool paused){if(paused&&Safe)service?.Save("autosave");}
 }
 }