using UnityEngine;
namespace Covenant.Audio {
 [CreateAssetMenu(menuName="Covenant/Audio/Music Profile")]
 public sealed class MusicProfile:ScriptableObject {
 public AudioClip Exploration,Combat;public AudioClip[] BossPhases;[Min(.05f)]public float FadeSeconds=2;[Range(0,1)]public float Volume=.8f;
 }
}