using UnityEngine;
namespace Covenant.Characters.Actions {
 public interface IWorldInteraction {
  bool CanInteract(CharacterActions actor);
  bool TryInteract(CharacterActions actor);
 }
 public interface IConsumableSource {
  bool CanConsume(CharacterActions actor);
  // Atomically remove one available unit and return its effects.
  bool TryConsume(CharacterActions actor,out Nutrition nutrition);
 }
 public readonly struct Nutrition {
  public readonly float Food,Water;
  public Nutrition(float food,float water){Food=food;Water=water;}
 }
 public interface IConversationEndpoint {
  bool TryBegin(CharacterActions actor);
  void End(CharacterActions actor);
 }
}