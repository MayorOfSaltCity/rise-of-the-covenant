using System.Text.Json;
namespace Covenant.WorldMemory;

public enum FactKind { Harm, Aid, Threat, Loss, Betrayal, Opportunity }
public sealed record MemoryFact(Guid MemoryId, FactKind Kind, string Actor, string Target, float Severity);
public sealed record Relationship(string Entity, float Attachment, float Trust);
public sealed record NpcSave(string Id, MindSnapshot Mind, Relationship[] Relationships);
public sealed record WorldSave(MemorySnapshot Memory, MemoryFact[] Facts, NpcSave[] Npcs);

public sealed class WorldMind
{
    public MemoryModel Memory { get; }
    private readonly Dictionary<Guid,MemoryFact> facts=new();
    private readonly Dictionary<string,(NpcMind Mind,Relationship[] Relationships)> npcs=new();
    public WorldMind(MemoryModel? memory=null) => Memory=memory??new();
    public void Register(string id,PersonalityProfile personality,Relationship[] relationships)
        => npcs.Add(id,(new NpcMind(Memory,id,personality),relationships.ToArray()));
    public void Describe(string witness,MemoryFact fact)
    {
        if(!Memory.Knows(witness,fact.MemoryId)) throw new InvalidOperationException("Unknown memory.");
        if(!float.IsFinite(fact.Severity)||fact.Severity<0||fact.Severity>1)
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
        var existing=entry.Mind.Snapshot().Associations.Select(a=>a.MemoryId).ToHashSet();
        foreach(var f in known)
        {
            if(existing.Contains(f.MemoryId)) continue;
            float attachment=f.Target==npc?1:entry.Relationships
                .Where(r=>r.Entity==f.Target).Select(r=>Math.Clamp(r.Attachment,0,1)).DefaultIfEmpty(0).Max();
            float severity=f.Severity, impact=severity*Math.Max(attachment,entry.Mind.Personality.Empathy*.5f);
            var meaning=f.Kind switch {
                FactKind.Harm => new MemoryMeaning(impact,f.Target==npc?severity:0,1,0,severity,0,0,0),
                FactKind.Loss => new MemoryMeaning(impact,0,1,0,0,0,0,0),
                FactKind.Threat => new MemoryMeaning(0,severity,1,0,severity,0,0,0),
                FactKind.Betrayal => new MemoryMeaning(impact,0,1,0,severity,0,0,0),
                FactKind.Aid => new MemoryMeaning(0,0,0,impact,0,0,0,impact),
                _ => new MemoryMeaning(0,0,0,0,0,0,0,severity)
            };
            entry.Mind.Remember(new(f.MemoryId,meaning,1,now));
        }
        return entry.Mind.Evaluate(now,elapsed,situation,known.Select(f=>f.MemoryId).ToArray());
    }
    public Response Choose(string npc,SituationalContext situation)=>npcs[npc].Mind.Choose(situation);
    public string Save()=>JsonSerializer.Serialize(new WorldSave(Memory.Snapshot(),facts.Values.ToArray(),
        npcs.Select(n=>new NpcSave(n.Key,n.Value.Mind.Snapshot(),n.Value.Relationships)).ToArray()));
    public static WorldMind Load(string json)
    {
        var save=JsonSerializer.Deserialize<WorldSave>(json)??throw new ArgumentException("Invalid save.");
        var world=new WorldMind(MemoryModel.Restore(save.Memory));
        foreach(var f in save.Facts)
        {
            var origin=save.Memory.Memories.Single(m=>m.Id==f.MemoryId).Originator;
            world.Describe(origin,f);
        }
        foreach(var n in save.Npcs) world.npcs.Add(n.Id,(NpcMind.Restore(world.Memory,n.Id,n.Mind),n.Relationships));
        return world;
    }
}
