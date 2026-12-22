using System;
using System.Collections.Generic;
using System.Linq;
namespace Covenant.WorldMemory {

// Structured subjective meaning, never inferred from free-form prose.
public readonly struct MemoryMeaning { public float Loss { get; } public float Threat { get; } public float Blame { get; } public float Benefit { get; } public float Violation { get; } public float Responsibility { get; } public float Novelty { get; } public float Opportunity { get; } [Newtonsoft.Json.JsonConstructor] public MemoryMeaning(float Loss, float Threat, float Blame, float Benefit, float Violation, float Responsibility, float Novelty, float Opportunity) { this.Loss=Loss; this.Threat=Threat; this.Blame=Blame; this.Benefit=Benefit; this.Violation=Violation; this.Responsibility=Responsibility; this.Novelty=Novelty; this.Opportunity=Opportunity; } }
public sealed record EmotionalAssociation(Guid MemoryId, MemoryMeaning Meaning,
    float Importance, DateTimeOffset RememberedAt);
public sealed record MindSnapshot(PersonalityProfile Personality, EmotionalState State,
    EmotionalAssociation[] Associations);
public enum Response { None, Confront, Flee, Withdraw, SeekSupport, Deliberate }

public sealed class NpcMind
{
    private readonly MemoryModel memory;
    private readonly string npc;
    private readonly Dictionary<Guid, EmotionalAssociation> associations = new();
    private MemoryAppraisal[] scratch = Array.Empty<MemoryAppraisal>();
    public PersonalityProfile Personality { get; }
    public EmotionalState State { get; private set; }
    public NpcMind(MemoryModel memory, string npc, PersonalityProfile personality)
    { this.memory=memory; this.npc=npc; Personality=personality; }

    public void Remember(EmotionalAssociation association)
    {
        if (!memory.Knows(npc, association.MemoryId))
            throw new InvalidOperationException("Memory inaccessible.");
        if (!(!float.IsNaN(association.Importance) && !float.IsInfinity(association.Importance)) || association.Importance < 0 || association.Importance > 1)
            throw new ArgumentOutOfRangeException(nameof(association));
        associations[association.MemoryId]=association;
    }

    // Explicit recall cues reactivate memories; otherwise salience decays.
    public EmotionalState Evaluate(DateTimeOffset now, float elapsedSeconds,
        in SituationalContext situation, ReadOnlySpan<Guid> cues)
    {
        if(scratch.Length<associations.Count) scratch=new MemoryAppraisal[associations.Count];
        int count=0;
        foreach(var a in associations.Values)
        {
            if(now<a.RememberedAt || !memory.Knows(npc,a.MemoryId)) continue;
            float days=(float)(now-a.RememberedAt).TotalDays;
            float salience=a.Importance*MathF.Exp(-days/30f);
            if(cues.IndexOf(a.MemoryId) >= 0) salience=a.Importance;
            var m=a.Meaning;
            scratch[count++]=new(a.MemoryId,m.Loss,m.Threat,m.Blame,m.Benefit,
                m.Violation,m.Responsibility,m.Novelty,m.Opportunity,salience);
        }
        State=EmotionModel.Evaluate(memory,npc,Personality,scratch.AsSpan(0,count),State,situation,elapsedSeconds);
        return State;
    }

    public Response Choose(in SituationalContext situation)
    {
        var x=EmotionModel.Inclinations(Personality,State,situation);
        var best=.05f; var result=Response.None;
        void Consider(float score,Response response)
        { if(score>best){best=score;result=response;} }
        Consider(x.Confront,Response.Confront); Consider(x.Flee,Response.Flee);
        Consider(x.Withdraw,Response.Withdraw); Consider(x.SeekSupport,Response.SeekSupport);
        Consider(x.Deliberate,Response.Deliberate);
        return result;
    }

    public MindSnapshot Snapshot()=>new(Personality,State,associations.Values.ToArray());
    public static NpcMind Restore(MemoryModel memory,string npc,MindSnapshot snapshot)
    {
        var mind=new NpcMind(memory,npc,snapshot.Personality){State=snapshot.State};
        foreach(var a in snapshot.Associations) mind.Remember(a);
        return mind;
    }
}

}