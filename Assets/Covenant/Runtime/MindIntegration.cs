using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
namespace Covenant.WorldMemory {

public enum FactKind { Harm, Aid, Threat, Loss, Betrayal, Opportunity }
public sealed record MemoryFact(Guid MemoryId, FactKind Kind, string Actor, string Target, float Severity);
public sealed record Relationship(string Entity, float Attachment, float Trust);
public sealed record NpcSave(string Id, MindSnapshot Mind, Relationship[] Relationships, EmotionalBelief[]? Beliefs = null);
public sealed record WorldSave(MemorySnapshot Memory, MemoryFact[] Facts, NpcSave[] Npcs);

public sealed class WorldMind
{
    public MemoryModel Memory { get; }
    private readonly Dictionary<Guid,MemoryFact> facts=new();
    private readonly Dictionary<string,(NpcMind Mind,Relationship[] Relationships)> npcs=new();
    private readonly Dictionary<string,List<EmotionalBelief>> beliefs=new();
    public void Believe(string npc, EmotionalBelief belief)
    {
        if(!npcs.ContainsKey(npc)||!Memory.Knows(npc,belief.EvidenceId)||!Memory.Knows(npc,belief.AboutMemoryId)) throw new InvalidOperationException("Unknown evidence.");
        if(!beliefs.TryGetValue(npc,out var list)) beliefs[npc]=list=new();
        list.RemoveAll(b=>b.EvidenceId==belief.EvidenceId && b.AboutMemoryId==belief.AboutMemoryId);
        list.Add(belief);
    }
    public WorldMind(MemoryModel? memory=null) => Memory=memory??new();
    public Relationship[] RelationshipsOf(string id)=>npcs.TryGetValue(id,out var entry)?entry.Relationships.ToArray():Array.Empty<Relationship>();
    public bool IsRegistered(string id)=>npcs.ContainsKey(id);
 public void Register(string id,PersonalityProfile personality,Relationship[] relationships)
        => npcs.Add(id,(new NpcMind(Memory,id,personality),relationships.ToArray()));
    public void Describe(string witness,MemoryFact fact)
    {
        if(!Memory.Knows(witness,fact.MemoryId)) throw new InvalidOperationException("Unknown memory.");
        if(!(!float.IsNaN(fact.Severity) && !float.IsInfinity(fact.Severity))||fact.Severity<0||fact.Severity>1)
            throw new ArgumentOutOfRangeException(nameof(fact));
        facts.Add(fact.MemoryId,fact);
    }
    public MemoryFact[] Infer(string npc,string actor) => facts.Values
        .Where(f=>f.Actor==actor && Memory.Knows(npc,f.MemoryId)).ToArray();

    public EmotionalState Evaluate(string npc,string actor,DateTimeOffset now,float elapsed,
        SituationalContext situation)
    {
        var entry=npcs[npc];
        var known=Infer(npc,actor);
        var existing=entry.Mind.Snapshot().Associations.ToDictionary(a=>a.MemoryId);
        var evidence=beliefs.TryGetValue(npc,out var list)?list.ToArray():Array.Empty<EmotionalBelief>();
        foreach(var f in known)
        {
            var inferred=EmotionalInference.Infer(Memory,npc,f,entry.Mind.Personality,entry.Relationships,evidence);
            var remembered=existing.TryGetValue(f.MemoryId,out var old)?old.RememberedAt:now;
            entry.Mind.Remember(new(f.MemoryId,inferred.Meaning,inferred.Salience,remembered));
        }
        return entry.Mind.Evaluate(now,elapsed,situation,known.Select(f=>f.MemoryId).ToArray());
    }
    public Response Choose(string npc,SituationalContext situation)=>npcs[npc].Mind.Choose(situation);
    public string Save()=>JsonConvert.SerializeObject(new WorldSave(Memory.Snapshot(),facts.Values.ToArray(),
        npcs.Select(n=>new NpcSave(n.Key,n.Value.Mind.Snapshot(),n.Value.Relationships,beliefs.TryGetValue(n.Key,out var list)?list.ToArray():Array.Empty<EmotionalBelief>())).ToArray()));
    public static WorldMind Load(string json)
    {
        var save=JsonConvert.DeserializeObject<WorldSave>(json)??throw new ArgumentException("Invalid save.");
        var world=new WorldMind(MemoryModel.Restore(save.Memory));
        foreach(var f in save.Facts)
        {
            var origin=save.Memory.Memories.Single(m=>m.Id==f.MemoryId).Originator;
            world.Describe(origin,f);
        }
        foreach(var n in save.Npcs) world.npcs.Add(n.Id,(NpcMind.Restore(world.Memory,n.Id,n.Mind),n.Relationships));
        foreach(var n in save.Npcs) foreach(var b in n.Beliefs??Array.Empty<EmotionalBelief>()) world.Believe(n.Id,b);
        return world;
    }
}

}