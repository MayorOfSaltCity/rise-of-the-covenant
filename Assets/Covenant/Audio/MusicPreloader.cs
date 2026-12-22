using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
namespace Covenant.Audio {
 public sealed class MusicPreloader:MonoBehaviour {
 [SerializeField] MusicProfile profile;readonly List<AsyncOperationHandle> pending=new();
 public void Preload(){Release();if(profile==null)return;var keys=new HashSet<string>();foreach(var key in profile.BossPhaseKeys??System.Array.Empty<string>())if(!string.IsNullOrWhiteSpace(key))keys.Add(key);foreach(var key in keys)pending.Add(Addressables.DownloadDependenciesAsync(key,false));}
 public void Release(){foreach(var h in pending)if(h.IsValid())Addressables.Release(h);pending.Clear();}
 void OnTriggerEnter(Collider other){if(other.CompareTag("Player"))Preload();}
 void OnDestroy(){Release();}
 }
}