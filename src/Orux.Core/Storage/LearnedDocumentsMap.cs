namespace Orux.Core.Storage;

/// <summary>Defines storage operations for learned documents.</summary>
public abstract class LearnedDocumentsMap
{
    /// <summary>Projects cited history data from learned documents.</summary>
    public sealed class CitedHistoryRow
    {
        /// <summary>Gets the event.</summary>
        public string Event { get; init; } = null!;
    }

    /// <summary>Projects replay learning data from learned documents.</summary>
    public sealed class ReplayLearningRow
    {
        /// <summary>Gets the record identifier.</summary>
        public string Id { get; init; } = null!;
        /// <summary>Gets the revision.</summary>
        public long Revision { get; init; }
    }

    /// <summary>Returns cited history for learned documents.</summary>
    public abstract List<CitedHistoryRow> CitedHistory(
        string cueId,
        long revision,
        string? origin,
        string profile);
    /// <summary>Returns replay learning for learned documents.</summary>
    public abstract List<ReplayLearningRow> ReplayLearning(
        string activation,
        string operation);
    /// <summary>Inserts learned documents data for learn document.</summary>
    public abstract int InsertLearnDocument(
        string documentId,
        long revision,
        string activation,
        string evidence,
        string batch);
}
