using UnityEngine;
using UnityEngine.SceneManagement;
namespace Covenant.Streaming {
 public sealed class TerrainSeams:MonoBehaviour {
 [SerializeField,Min(.001f)]float tolerance=.05f;
 void OnEnable(){SceneManager.sceneLoaded+=Loaded;SceneManager.sceneUnloaded+=Unloaded;Refresh();}
 void OnDisable(){SceneManager.sceneLoaded-=Loaded;SceneManager.sceneUnloaded-=Unloaded;}
 void Loaded(Scene s,LoadSceneMode mode)=>Refresh();void Unloaded(Scene s)=>Refresh();
 bool Near(float a,float b)=>Mathf.Abs(a-b)<=tolerance;
 public void Refresh(){var all=Terrain.activeTerrains;foreach(var t in all){if(t.terrainData==null)continue;Terrain l=null,r=null,b=null,f=null;var p=t.transform.position;var size=t.terrainData.size;foreach(var n in all){if(n==t||n.terrainData==null)continue;var q=n.transform.position;var ns=n.terrainData.size;if(Near(p.z,q.z)&&Near(size.z,ns.z)){if(Near(q.x+ns.x,p.x))l=n;if(Near(p.x+size.x,q.x))r=n;}if(Near(p.x,q.x)&&Near(size.x,ns.x)){if(Near(q.z+ns.z,p.z))b=n;if(Near(p.z+size.z,q.z))f=n;}}t.SetNeighbors(l,f,r,b);}}
 }
}