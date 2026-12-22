using System;
using System.Collections.Generic;
using UnityEngine;
using Covenant.Persistence;
using Covenant.Quests;
namespace Covenant.Navigation {
 public sealed class WorldMap:MonoBehaviour,ISaveParticipant {
 [SerializeField] WorldMapDefinition definition;[SerializeField] WorldSaveService service;[SerializeField] QuestJournal quests;
 readonly HashSet<string> discovered=new HashSet<string>(StringComparer.Ordinal);
 public string Current{get;private set;}public string Waypoint{get;private set;}
 public string SaveKey=>"world:map";public event Action Changed;
 public MapLocation[] Locations=>definition==null?Array.Empty<MapLocation>():definition.Locations??Array.Empty<MapLocation>();
 public MapLocation Find(string id)=>Array.Find(Locations,x=>x!=null&&x.Id==id);
 bool Allowed(string flag)=>string.IsNullOrEmpty(flag)||(quests!=null?quests:QuestJournal.Instance)?.HasFlag(flag)==true;
 public bool Known(string id)=>discovered.Contains(id)||Find(id)?.InitiallyKnown==true;
 void OnEnable(){if(service==null)service=WorldSaveService.Instance;service?.Register(this);}
 void OnDisable(){service?.Unregister(this);}
 public bool Discover(string id){var p=Find(id);if(p==null||!Allowed(p.RequiredFlag)||!discovered.Add(id))return false;Changed?.Invoke();return true;}
 public bool Arrive(string id){var p=Find(id);if(p==null||!Allowed(p.RequiredFlag))return false;bool moved=Current!=id;discovered.Add(id);Current=id;if(Waypoint==id)Waypoint=null;if(moved)QuestEventBridge.Instance?.Visited(Guid.NewGuid().ToString(),id);Changed?.Invoke();return true;}
 public bool SetWaypoint(string id){if(id!=null&&(!Known(id)||Find(id)==null))return false;Waypoint=id;Changed?.Invoke();return true;}
 public bool QuestMarker(string id)=>(quests!=null?quests:QuestJournal.Instance)?.HasVisitObjective(id)==true;
 public double RouteCost(string[] route){double total=0;for(int i=1;i<route.Length;i++){double best=double.PositiveInfinity;foreach(var e in definition.Links??Array.Empty<MapLink>())if(e!=null&&Allowed(e.RequiredFlag)&&e.Cost>0&&!float.IsInfinity(e.Cost)&&((e.From==route[i-1]&&e.To==route[i])||(!e.OneWay&&e.To==route[i-1]&&e.From==route[i])))best=Math.Min(best,e.Cost);total+=best;}return total;}
 public string[] Route(string from,string to){if(Find(from)==null||Find(to)==null||!Known(from)||!Known(to)||!Allowed(Find(from).RequiredFlag)||!Allowed(Find(to).RequiredFlag))return Array.Empty<string>();var dist=new Dictionary<string,double>();var previous=new Dictionary<string,string>();var open=new HashSet<string>();foreach(var p in Locations)if(p!=null&&Known(p.Id)&&Allowed(p.RequiredFlag)){open.Add(p.Id);dist[p.Id]=double.PositiveInfinity;}dist[from]=0;while(open.Count>0){string u=null;double best=double.PositiveInfinity;foreach(var id in open)if(dist[id]<best){best=dist[id];u=id;}if(u==null)break;open.Remove(u);if(u==to){var path=new List<string>{u};while(previous.TryGetValue(u,out var parent)){u=parent;path.Add(u);}path.Reverse();return path.ToArray();}foreach(var edge in definition.Links??Array.Empty<MapLink>()){if(edge==null||edge.Cost<=0||float.IsNaN(edge.Cost)||float.IsInfinity(edge.Cost)||!Allowed(edge.RequiredFlag))continue;string v=edge.From==u?edge.To:!edge.OneWay&&edge.To==u?edge.From:null;if(v==null||!open.Contains(v))continue;double cost=best+edge.Cost;if(cost<dist[v]){dist[v]=cost;previous[v]=u;}}}return Array.Empty<string>();}
 public string Capture()=>JsonUtility.ToJson(new MapSnapshot{Discovered=new List<string>(discovered).ToArray(),Current=Current,Waypoint=Waypoint});
 public void Validate(string payload){var s=JsonUtility.FromJson<MapSnapshot>(payload);if(s==null||s.Discovered==null)throw new ArgumentException("Invalid map");var ids=new HashSet<string>();foreach(var id in s.Discovered)if(Find(id)==null||!ids.Add(id))throw new ArgumentException("Invalid discovery");foreach(var id in new[]{s.Current,s.Waypoint})if(!string.IsNullOrEmpty(id)&&(Find(id)==null||!ids.Contains(id)&&!Find(id).InitiallyKnown))throw new ArgumentException("Invalid map location");}
 public void Restore(string payload){Validate(payload);var s=JsonUtility.FromJson<MapSnapshot>(payload);discovered.Clear();foreach(var id in s.Discovered)discovered.Add(id);Current=string.IsNullOrEmpty(s.Current)?null:s.Current;Waypoint=string.IsNullOrEmpty(s.Waypoint)?null:s.Waypoint;Changed?.Invoke();}
 }
}