using UnityEngine;
using Covenant.Combat;
namespace Covenant.Cinematics {
 public sealed class CinematicMusicClock:MonoBehaviour {
 [SerializeField] BossMusic music;[SerializeField] CinematicDirector director;
 public bool Begin(CinematicDefinition scene){if(music==null||director==null||!music.Playing)return false;return director.BeginSynced(scene,music);}
 }
}