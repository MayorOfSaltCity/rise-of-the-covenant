using System;
using UnityEngine;
namespace Covenant.Navigation {
 [Serializable] public sealed class MapLocation {public string Id,Name,Region,RequiredFlag,Scene;public Vector2 Position;public bool InitiallyKnown,FastTravel;}
 [Serializable] public sealed class MapLink {public string From,To,RequiredFlag;[Min(0.01f)]public float Cost=1;public bool OneWay;}
 [CreateAssetMenu(menuName="Covenant/World Map")]
 public sealed class WorldMapDefinition:ScriptableObject {public MapLocation[] Locations;public MapLink[] Links;}
 [Serializable] public sealed class MapSnapshot {public string[] Discovered;public string Current,Waypoint;}
}