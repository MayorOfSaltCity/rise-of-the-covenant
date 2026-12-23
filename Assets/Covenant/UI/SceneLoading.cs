using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using Covenant.Core;
namespace Covenant.UI {
 public sealed class SceneLoading:MonoBehaviour {
  public float Progress {get;private set;}
  public string Error {get;private set;}
  public bool Busy {get;private set;}
  public bool Begin(string scene){
   if(Busy)return false;
   Error=null;Progress=0;
   if(string.IsNullOrWhiteSpace(scene)||!Application.CanStreamedLevelBeLoaded(scene)){Error="Scene is not configured in build settings.";return false;}
   var life=GameLifecycle.Instance;
   if(life==null||!life.Enter(GameMode.Loading)){Error="Loading is not permitted from the current mode.";return false;}
   var save=Covenant.Persistence.WorldSaveService.Instance;if(save!=null){save.ResetWorld();save.BeginSceneLoad();}Busy=true;StartCoroutine(Load(scene));return true;
  }
  IEnumerator Load(string scene){
   AsyncOperation operation=null;
   try{operation=SceneManager.LoadSceneAsync(scene,LoadSceneMode.Single);}
   catch(Exception e){Error=e.Message;}
   if(operation==null){Covenant.Persistence.WorldSaveService.Instance?.EndSceneLoad();Busy=false;GameLifecycle.Instance.Enter(GameMode.MainMenu);yield break;}
   while(!operation.isDone){Progress=Mathf.Clamp01(operation.progress/.9f);yield return null;}
   Covenant.Persistence.WorldSaveService.Instance?.EndSceneLoad();Progress=1;Busy=false;GameLifecycle.Instance.Enter(GameMode.Exploration);
  }
 }
}