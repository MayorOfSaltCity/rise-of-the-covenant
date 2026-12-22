using System;
using System.Collections.Generic;
using System.Linq;
namespace Covenant.WorldMemory {

public readonly struct PersonalityProfile { public float Aggression { get; } public float Courage { get; } public float Empathy { get; } public float Resilience { get; } public float Impulsivity { get; } public float Attachment { get; } public float Vengefulness { get; } public float SelfPreservation { get; } [Newtonsoft.Json.JsonConstructor] public PersonalityProfile(float Aggression, float Courage, float Empathy, float Resilience, float Impulsivity, float Attachment, float Vengefulness, float SelfPreservation) { this.Aggression=Aggression; this.Courage=Courage; this.Empathy=Empathy; this.Resilience=Resilience; this.Impulsivity=Impulsivity; this.Attachment=Attachment; this.Vengefulness=Vengefulness; this.SelfPreservation=SelfPreservation; } }

public readonly struct EmotionalState { public float Anger { get; } public float Fear { get; } public float Grief { get; } public float Joy { get; } public float Disgust { get; } public float Shame { get; } public float Surprise { get; } public float Hope { get; } [Newtonsoft.Json.JsonConstructor] public EmotionalState(float Anger, float Fear, float Grief, float Joy, float Disgust, float Shame, float Surprise, float Hope) { this.Anger=Anger; this.Fear=Fear; this.Grief=Grief; this.Joy=Joy; this.Disgust=Disgust; this.Shame=Shame; this.Surprise=Surprise; this.Hope=Hope; } }

public readonly struct MemoryAppraisal { public Guid MemoryId { get; } public float Loss { get; } public float Threat { get; } public float Blame { get; } public float Benefit { get; } public float Violation { get; } public float Responsibility { get; } public float Novelty { get; } public float Opportunity { get; } public float Salience { get; } [Newtonsoft.Json.JsonConstructor] public MemoryAppraisal(Guid MemoryId, float Loss, float Threat, float Blame, float Benefit, float Violation, float Responsibility, float Novelty, float Opportunity, float Salience) { this.MemoryId=MemoryId; this.Loss=Loss; this.Threat=Threat; this.Blame=Blame; this.Benefit=Benefit; this.Violation=Violation; this.Responsibility=Responsibility; this.Novelty=Novelty; this.Opportunity=Opportunity; this.Salience=Salience; } }

public readonly struct SituationalContext { public float Danger { get; } public float AbilityToFight { get; } public float EscapeOpportunity { get; } public float Support { get; } [Newtonsoft.Json.JsonConstructor] public SituationalContext(float Danger, float AbilityToFight, float EscapeOpportunity, float Support) { this.Danger=Danger; this.AbilityToFight=AbilityToFight; this.EscapeOpportunity=EscapeOpportunity; this.Support=Support; } }

public readonly struct BehaviourInclinations { public float Confront { get; } public float Flee { get; } public float Withdraw { get; } public float SeekSupport { get; } public float Deliberate { get; } [Newtonsoft.Json.JsonConstructor] public BehaviourInclinations(float Confront, float Flee, float Withdraw, float SeekSupport, float Deliberate) { this.Confront=Confront; this.Flee=Flee; this.Withdraw=Withdraw; this.SeekSupport=SeekSupport; this.Deliberate=Deliberate; } }

public static class EmotionModel
{
    private static float Unit(float x) => (!float.IsNaN(x) && !float.IsInfinity(x))
        ? Math.Clamp(x, 0f, 1f) : throw new ArgumentOutOfRangeException(nameof(x));
    private static float Merge(float a, float b) => 1f - (1f - Unit(a)) * (1f - Unit(b));
    private static float Approach(float old, float target, float weight) =>
        Unit(old) + (Unit(target) - Unit(old)) * weight;

    // Appraisals are NPC-specific interpretations, not objective memory properties.
    // Unknown memories never contribute. No event dispatch or autonomous action.
    public static EmotionalState Evaluate(MemoryModel memory, string npc,
        in PersonalityProfile p, ReadOnlySpan<MemoryAppraisal> appraisals,
        in EmotionalState previous, in SituationalContext situation, float elapsedSeconds)
    {
        if (!(!float.IsNaN(elapsedSeconds) && !float.IsInfinity(elapsedSeconds)) || elapsedSeconds < 0)
            throw new ArgumentOutOfRangeException(nameof(elapsedSeconds));
        float aggression = Unit(p.Aggression), courage = Unit(p.Courage),
            empathy = Unit(p.Empathy), resilience = Unit(p.Resilience),
            attachment = Unit(p.Attachment), vengeance = Unit(p.Vengefulness);
        float anger=0, fear=0, grief=0, joy=0, disgust=0, shame=0, surprise=0, hope=0;
        for (int i=0; i<appraisals.Length; i++)
        {
            ref readonly var a = ref appraisals[i];
            if (!memory.Knows(npc, a.MemoryId)) continue;
            // Caller supplies one appraisal per memory; reject duplicates.
            for (int j=0; j<i; j++)
                if (appraisals[j].MemoryId == a.MemoryId)
                    throw new ArgumentException("Duplicate memory appraisal.");
            float s=Unit(a.Salience), loss=Unit(a.Loss), threat=Unit(a.Threat),
                blame=Unit(a.Blame), violation=Unit(a.Violation);
            anger=Merge(anger,s*blame*Math.Max(loss,violation)*(.25f+.5f*aggression+.25f*vengeance));
            grief=Merge(grief,s*loss*(.4f+.6f*attachment)*(1f-.25f*resilience));
            fear=Merge(fear,s*threat*(.95f-.5f*courage-.15f*resilience));
            joy=Merge(joy,s*Unit(a.Benefit));
            disgust=Merge(disgust,s*violation*(.5f+.5f*empathy));
            shame=Merge(shame,s*Unit(a.Responsibility)*violation);
            surprise=Merge(surprise,s*Unit(a.Novelty));
            hope=Merge(hope,s*Unit(a.Opportunity));
        }
        fear=Merge(fear,Unit(situation.Danger)*(1f-.5f*courage));
        hope=Merge(hope,Unit(situation.Support)*.5f);
        float w=1f-MathF.Exp(-elapsedSeconds*(.2f+.8f*resilience));
        return new(Approach(previous.Anger,anger,w),Approach(previous.Fear,fear,w),
            Approach(previous.Grief,grief,w),Approach(previous.Joy,joy,w),
            Approach(previous.Disgust,disgust,w),Approach(previous.Shame,shame,w),
            Approach(previous.Surprise,surprise,w),Approach(previous.Hope,hope,w));
    }

    public static BehaviourInclinations Inclinations(in PersonalityProfile p,
        in EmotionalState e, in SituationalContext s)
    {
        float aggression=Unit(p.Aggression), courage=Unit(p.Courage),
            resilience=Unit(p.Resilience), impulse=Unit(p.Impulsivity),
            preservation=Unit(p.SelfPreservation), danger=Unit(s.Danger);
        return new(
            Unit(e.Anger)*(.2f+.8f*aggression)*(.3f+.7f*courage)*Unit(s.AbilityToFight)*(1f-danger*preservation),
            Unit(e.Fear)*(.3f+.7f*preservation)*(1f-.5f*courage)*Unit(s.EscapeOpportunity),
            Unit(e.Grief)*(1f-.5f*resilience)*(1f-.4f*aggression),
            Math.Max(Unit(e.Grief),Unit(e.Fear))*Unit(s.Support),
            Unit(e.Anger)*(1f-impulse)*Math.Max(danger,1f-Unit(s.AbilityToFight)));
    }
}

}