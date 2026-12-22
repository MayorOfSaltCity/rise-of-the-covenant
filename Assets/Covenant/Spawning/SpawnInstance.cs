using UnityEngine;
namespace Covenant.Spawning {
 public sealed class SpawnInstance:MonoBehaviour {
 public string Id{get;private set;}public SpawnDefinition Definition{get;private set;}public SpawnDirector Director{get;private set;}
 public void Bind(SpawnDirector director,string id,SpawnDefinition definition){Director=director;Id=id;Definition=definition;}
 public bool Consume()=>Director!=null&&Director.Consume(this);
 void OnDestroy(){if(Director!=null)Director.Detach(this);}
 }
 }