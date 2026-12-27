namespace Orux.Core.Storage;

/// <summary>Defines storage operations for brain beliefs.</summary>
public abstract class BrainBeliefsMap
{
    /// <summary>Projects beliefs data from brain beliefs.</summary>
    public sealed class BeliefsRow
    {
        /// <summary>Gets the run.</summary>
        public string? Run { get; init; }
        /// <summary>Gets the belief.</summary>
        public string? Belief { get; init; }
        /// <summary>Gets the opposed.</summary>
        public string? Opposed { get; init; }
        /// <summary>Gets the record identifier.</summary>
        public string Id { get; init; } = null!;
        /// <summary>Gets the events.</summary>
        public string Events { get; init; } = null!;
        /// <summary>Gets the state.</summary>
        public string State { get; init; } = null!;
    }

    /// <summary>Projects recall beliefs data from brain beliefs.</summary>
    public sealed class RecallBeliefsRow
    {
        /// <summary>Gets the topic.</summary>
        public string Topic { get; init; } = null!;
        /// <summary>Gets the run.</summary>
        public string Run { get; init; } = null!;
        /// <summary>Gets the reply.</summary>
        public string Reply { get; init; } = null!;
        /// <summary>Gets the event.</summary>
        public string Event { get; init; } = null!;
    }

    /// <summary>Returns beliefs for brain beliefs.</summary>
    public abstract List<BeliefsRow> Beliefs(int firstCharacter, string topic, long offset);
    /// <summary>Returns experience identifiers for brain beliefs.</summary>
    public abstract List<string> ExperienceIds(string id);
    /// <summary>Reads brain beliefs data for require new evidence.</summary>
    public abstract object? ReadRequireNewEvidence(string events, string topic);
    /// <summary>Reads brain beliefs data for require new evidence topic.</summary>
    public abstract long? ReadRequireNewEvidenceTopic(string topic);
    /// <summary>Returns recall beliefs for brain beliefs.</summary>
    public abstract List<RecallBeliefsRow> RecallBeliefs(string text, int limit);
    /// <summary>Inserts brain beliefs data for consolidate.</summary>
    public abstract int InsertConsolidate(string eventArg, string topic, string events);
    /// <summary>Updates brain beliefs data for review belief.</summary>
    public abstract int UpdateReviewBelief(string decision, string topic, string eventArg);
    /// <summary>Updates brain beliefs data for review belief decision.</summary>
    public abstract int UpdateReviewBeliefDecision(string topic);
}
