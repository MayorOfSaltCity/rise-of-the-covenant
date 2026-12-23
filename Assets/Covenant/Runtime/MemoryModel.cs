using System;
using System.Collections.Generic;
using System.Linq;
namespace Covenant.WorldMemory {

public sealed record Memory(Guid Id, string Subject, string Originator, string Location,
    DateTimeOffset OccurredAt, string Content);
public sealed record KnowledgeLink(string Knower, Guid MemoryId, string? SharedBy,
    DateTimeOffset AcquiredAt);
public sealed record MemoryConnection(Guid From, Guid To, string Relation);

public sealed partial class MemoryModel
{
    private readonly Dictionary<Guid, Memory> memories = new();
    private readonly Dictionary<(string, Guid), KnowledgeLink> knowledge = new();
    private readonly HashSet<MemoryConnection> connections = new();

    public void Add(Memory memory)
    {
        if (memory == null) throw new ArgumentNullException(nameof(memory));
        if (memory.Id == Guid.Empty || string.IsNullOrWhiteSpace(memory.Originator)
            || string.IsNullOrWhiteSpace(memory.Subject))
            throw new ArgumentException("Memory requires identity, originator and subject.");
        memories.Add(memory.Id, memory);
        knowledge.Add((memory.Originator, memory.Id),
            new(memory.Originator, memory.Id, null, memory.OccurredAt));
    }

    public void CompressConversation(Guid id,string content)
    {
        if(!memories.TryGetValue(id,out var memory)||!memory.Content.StartsWith("Conversation: ",StringComparison.Ordinal))return;
        memories[id]=memory with { Content=content };
    }
    public IReadOnlyList<Memory> KnownNews(string npc) =>
        memories.Values.Where(m=>Knows(npc,m.Id)&&!m.Content.StartsWith("Conversation: ",StringComparison.Ordinal))
        .OrderByDescending(m=>m.OccurredAt).ToArray();
    public bool Knows(string npc, Guid id) => knowledge.ContainsKey((npc, id));

    public void Share(string source, string recipient, Guid id, DateTimeOffset at)
    {
        if (string.IsNullOrWhiteSpace(recipient)) throw new ArgumentException("Recipient required.");
        if (!knowledge.TryGetValue((source, id), out var link) || at < link.AcquiredAt)
            throw new InvalidOperationException("No valid source knowledge at sharing time.");
        knowledge.TryAdd((recipient, id), new(recipient, id, source, at));
    }

    public void Connect(string npc, Guid from, Guid to, string relation)
    {
        if (!Knows(npc, from) || !Knows(npc, to))
            throw new InvalidOperationException("Both memories must be accessible.");
        if (from == to || string.IsNullOrWhiteSpace(relation))
            throw new ArgumentException("Distinct memories and relation required.");
        connections.Add(new(from, to, relation));
    }

    public IReadOnlyList<Memory> Recall(string npc, string subject) =>
        memories.Values.Where(m => Knows(npc, m.Id) &&
            string.Equals(m.Subject, subject, StringComparison.Ordinal)).ToArray();

    public IReadOnlyList<MemoryConnection> Connections(string npc) =>
        connections.Where(c => Knows(npc, c.From) && Knows(npc, c.To)).ToArray();

    public KnowledgeLink? Provenance(string npc, Guid id) =>
        knowledge.GetValueOrDefault((npc, id));

    // Asking is itself a memory, held initially by the person asked.
    public void Ask(Guid id, string asker, string recipient, string subject,
        string location, DateTimeOffset at)
    {
        Add(new(id, subject, recipient, location, at, $"Inquiry by {asker}"));
        Share(recipient, asker, id, at);
        inquiries.Add(id, new(id, asker, recipient));
    }

    // Valuation policy is supplied by the consumer, not hardcoded in memory.
    public decimal Value(string npc, Guid id, Func<Memory, IReadOnlyList<Memory>, decimal> policy)
    {
        if (!Knows(npc, id)) throw new InvalidOperationException("Memory inaccessible.");
        var memory = memories[id];
        return policy(memory, Recall(npc, memory.Subject));
    }
}

}