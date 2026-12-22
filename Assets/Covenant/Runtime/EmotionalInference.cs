using System;
using System.Collections.Generic;
using System.Linq;
namespace Covenant.WorldMemory {

// Subjective beliefs are separate from objective facts. Evidence must be accessible.
public sealed record EmotionalBelief(Guid EvidenceId, Guid AboutMemoryId,
    float Justification, float Confidence);
public readonly struct EmotionalInferenceResult { public MemoryMeaning Meaning { get; } public float Salience { get; } [Newtonsoft.Json.JsonConstructor] public EmotionalInferenceResult(MemoryMeaning Meaning, float Salience) { this.Meaning=Meaning; this.Salience=Salience; } }
public static class EmotionalInference
{
    private static float U(float x)=>(!float.IsNaN(x) && !float.IsInfinity(x))?Math.Clamp(x,0,1):throw new ArgumentOutOfRangeException(nameof(x));
    public static EmotionalInferenceResult Infer(MemoryModel memory,string npc,MemoryFact fact,
        PersonalityProfile personality,ReadOnlySpan<Relationship> relationships,
        ReadOnlySpan<EmotionalBelief> beliefs)
    {
        if(!memory.Knows(npc,fact.MemoryId)) throw new InvalidOperationException("Unknown memory.");
        float attachment=0, targetTrust=0, actorTrust=0, justification=0, weight=0;
        foreach(var r in relationships)
        {
            if(r.Entity==fact.Target){attachment=U(r.Attachment);targetTrust=Math.Clamp(r.Trust,-1,1);}
            if(r.Entity==fact.Actor) actorTrust=Math.Clamp(r.Trust,-1,1);
        }
        if(fact.Target==npc){attachment=1;targetTrust=1;}
        foreach(var b in beliefs)
        {
            if(b.AboutMemoryId!=fact.MemoryId || !memory.Knows(npc,b.EvidenceId)) continue;
            float c=U(b.Confidence); justification+=U(b.Justification)*c;weight+=c;
        }
        justification=weight>0?justification/weight:0;
        float severity=U(fact.Severity), empathy=U(personality.Empathy);
        float bond=Math.Max(attachment,Math.Max(0,targetTrust)*.5f);
        float hostility=Math.Max(0,-targetTrust)*(1-attachment);
        float harm=fact.Kind is FactKind.Harm or FactKind.Loss or FactKind.Betrayal?severity:0;
        float threat=fact.Kind==FactKind.Threat?severity:0;
        float aid=fact.Kind==FactKind.Aid?severity:0;
        float loss=harm*Math.Max(bond,empathy*.4f);
        float violation=Math.Max(harm,threat)*(1-justification)*(.4f+.6f*empathy);
        float blame=(1-justification)*(.75f+.25f*Math.Max(0,-actorTrust));
        float relief=harm*hostility*(.3f+.7f*justification);
        float betrayal=harm*Math.Max(0,actorTrust)*(1-justification);
        float benefit=Math.Max(relief,aid*Math.Max(bond,empathy*.4f));
        float danger=Math.Max(threat,harm*(fact.Target==npc?1:Math.Max(0,-actorTrust)*.5f));
        float responsibility=fact.Actor==npc?1:0;
        float hope=Math.Max(benefit,fact.Kind==FactKind.Opportunity?severity:0);
        return new(new(loss,danger,blame,benefit,Math.Max(violation,betrayal),
            responsibility,0,hope),1);
    }
}

}