namespace Orux.Core.Storage;

internal abstract class BrainBeliefsMap
{
    internal sealed class BeliefsRow
    {
        internal string? Run { get; init; }
        internal string? Belief { get; init; }
        internal string? Opposed { get; init; }
        internal string Id { get; init; } = null!;
        internal string Events { get; init; } = null!;
        internal string State { get; init; } = null!;
    }

    internal sealed class RecallBeliefsRow
    {
        internal string Topic { get; init; } = null!;
        internal string Run { get; init; } = null!;
        internal string Reply { get; init; } = null!;
        internal string Event { get; init; } = null!;
    }

    internal abstract List<BeliefsRow> Beliefs(int firstCharacter, string topic, long offset);
    internal abstract List<string> ExperienceIds(string id);
    internal abstract object? ReadRequireNewEvidence(string events, string topic);
    internal abstract long? ReadRequireNewEvidenceTopic(string topic);
    internal abstract List<RecallBeliefsRow> RecallBeliefs(string text, int limit);
    internal abstract int InsertConsolidate(string eventArg, string topic, string events);
    internal abstract int UpdateReviewBelief(string decision, string topic, string eventArg);
    internal abstract int UpdateReviewBeliefDecision(string topic);
}
