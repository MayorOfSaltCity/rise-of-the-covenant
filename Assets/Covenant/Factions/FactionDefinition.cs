using UnityEngine;
namespace Covenant.Factions {
 [CreateAssetMenu(menuName="Covenant/Faction")]
 public sealed class FactionDefinition:ScriptableObject {public string Id,DisplayName,RequiredFlag;[Range(-100,100)]public int InitialReputation;}
 [System.Serializable]public sealed class FactionRelation {public string From,To;[Range(-100,100)]public int Standing;}
 [System.Serializable]public sealed class Territory {public string Id,Owner;}
 [System.Serializable]public sealed class ReputationEntry {public string Id;public int Value;}
 [System.Serializable]public sealed class FactionSnapshot {public ReputationEntry[] Reputation;public FactionRelation[] Relations;public Territory[] Territories;public string[] Events;public string Allegiance;}
 public enum ReputationTier {Hostile,Unfriendly,Neutral,Friendly,Allied}
}