namespace Covenant.WorldMemory;

public readonly record struct PersonalityProfile(float Aggression, float Courage,
    float Empathy, float Resilience, float Impulsivity, float Attachment,
    float Vengefulness, float SelfPreservation);

public readonly record struct EmotionalState(float Anger, float Fear, float Grief,
    float Joy, float Disgust, float Shame, float Surprise, float Hope);

public readonly record struct MemoryAppraisal(Guid MemoryId, float Loss, float Threat,
    float Blame, float Benefit, float Violation, float Responsibility,
    float Novelty, float Opportunity, float Salience);

public readonly record struct SituationalContext(float Danger, float AbilityToFight,
    float EscapeOpportunity, float Support);

public readonly record struct BehaviourInclinations(float Confront, float Flee,
    float Withdraw, float SeekSupport, float Deliberate);

public static class EmotionModel
{
    private static float Unit(float x) => float.IsFinite(x)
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
        if (!float.IsFinite(elapsedSeconds) || elapsedSeconds < 0)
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
