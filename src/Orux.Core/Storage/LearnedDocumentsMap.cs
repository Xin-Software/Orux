namespace Orux.Core.Storage;

internal abstract class LearnedDocumentsMap
{
    internal sealed class CitedHistoryRow
    {
        internal string Event { get; init; } = null!;
    }

    internal sealed class ReplayLearningRow
    {
        internal string Id { get; init; } = null!;
        internal long Revision { get; init; }
    }

    internal abstract List<CitedHistoryRow> CitedHistory(
        string cueId,
        long revision,
        string? origin,
        string profile);
    internal abstract List<ReplayLearningRow> ReplayLearning(
        string activation,
        string operation);
    internal abstract int InsertLearnDocument(
        string documentId,
        long revision,
        string activation,
        string evidence,
        string batch);
}
