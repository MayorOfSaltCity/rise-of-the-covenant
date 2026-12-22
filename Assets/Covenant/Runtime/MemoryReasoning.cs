using System;
using System.Collections.Generic;
using System.Linq;
namespace Covenant.WorldMemory {
public sealed record Inquiry(Guid MemoryId,string Asker,string Recipient);
public sealed record MemorySnapshot(Memory[] Memories,KnowledgeLink[] Links,
    MemoryConnection[] Connections,Inquiry[] Inquiries);
public readonly struct MarketQuote { public decimal Price { get; } public int KnownInquiries { get; } public int KnownAlternatives { get; } [Newtonsoft.Json.JsonConstructor] public MarketQuote(decimal Price, int KnownInquiries, int KnownAlternatives) { this.Price=Price; this.KnownInquiries=KnownInquiries; this.KnownAlternatives=KnownAlternatives; } }
public sealed partial class MemoryModel
{
    private readonly Dictionary<Guid,Inquiry> inquiries=new();

    // Associations are derived only from knowledge accessible to this NPC.
    public IReadOnlyList<MemoryConnection> Associate(string npc,Guid id)
    {
        if(!Knows(npc,id)) throw new InvalidOperationException("Memory inaccessible.");
        var m=memories[id];
        var result=new List<MemoryConnection>();
        foreach(var other in memories.Values)
        {
            if(other.Id==id || !Knows(npc,other.Id)) continue;
            if(m.Subject==other.Subject) result.Add(new(id,other.Id,"subject"));
            if(m.Location==other.Location && !string.IsNullOrWhiteSpace(m.Location))
                result.Add(new(id,other.Id,"location"));
            if(m.Originator==other.Originator) result.Add(new(id,other.Id,"originator"));
        }
        return result;
    }

    // Distinct known recipients are evidence of demand, not omniscient demand.
    // Alternatives must be supplied as known, independently verified offers.
    public MarketQuote Quote(string seller,Guid id,string buyer,decimal basePrice,
        IReadOnlyCollection<Guid> alternativeOffers)
    {
        if(!Knows(seller,id)) throw new InvalidOperationException("Memory inaccessible.");
        if(basePrice<0) throw new ArgumentOutOfRangeException(nameof(basePrice));
        var subject=memories[id].Subject;
        int demand=inquiries.Values.Where(q=>q.Asker==buyer && Knows(seller,q.MemoryId)
            && memories[q.MemoryId].Subject==subject).Select(q=>q.Recipient).Distinct().Count();
        int supply=alternativeOffers.Distinct().Count(x=>x!=id && Knows(seller,x)
            && memories[x].Subject==subject && !inquiries.ContainsKey(x));
        return new(decimal.Round(basePrice*(1m+.3m*demand)/(1m+.5m*supply),2),demand,supply);
    }

    public MemorySnapshot Snapshot()=>new(memories.Values.ToArray(),knowledge.Values.ToArray(),
        connections.ToArray(),inquiries.Values.ToArray());

    public static MemoryModel Restore(MemorySnapshot snapshot)
    {
        var model=new MemoryModel();
        foreach(var m in snapshot.Memories) model.Add(m);
        var pending=snapshot.Links.Where(l=>l.SharedBy!=null).ToList();
        while(pending.Count>0)
        {
            int before=pending.Count;
            for(int i=pending.Count-1;i>=0;i--)
            {
                var l=pending[i];
                if(!model.Knows(l.SharedBy!,l.MemoryId)) continue;
                model.Share(l.SharedBy!,l.Knower,l.MemoryId,l.AcquiredAt);
                pending.RemoveAt(i);
            }
            if(before==pending.Count) throw new InvalidOperationException("Invalid provenance chain.");
        }
        if(!model.knowledge.Values.ToHashSet().SetEquals(snapshot.Links))
            throw new InvalidOperationException("Invalid knowledge snapshot.");
        foreach(var c in snapshot.Connections)
        {
            if(!model.knowledge.Keys.Any(k=>k.Item2==c.From && model.Knows(k.Item1,c.To)))
                throw new InvalidOperationException("Invalid association.");
            model.connections.Add(c);
        }
        foreach(var q in snapshot.Inquiries)
        {
            if(!model.Knows(q.Asker,q.MemoryId)||!model.Knows(q.Recipient,q.MemoryId)
                ||model.memories[q.MemoryId].Originator!=q.Recipient)
                throw new InvalidOperationException("Invalid inquiry.");
            model.inquiries.Add(q.MemoryId,q);
        }
        return model;
    }
}

}