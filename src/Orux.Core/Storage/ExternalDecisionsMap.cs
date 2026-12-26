namespace Orux.Core.Storage;

internal abstract class ExternalDecisionsMap
{
    internal sealed class ExternalDecisionRow
    {
        internal string Checkpoint { get; init; } = null!;
        internal string Digest { get; init; } = null!;
        internal string Outcome { get; init; } = null!;
    }

    internal abstract object? CountRun(string run);
    internal abstract List<ExternalDecisionRow> ExternalDecision(
        string run,
        string key);
    internal abstract int InsertExternalDecisionIntent(
        string run,
        string key,
        string checkpoint,
        string digest,
        string operation);
    internal abstract int UpdateExternalDecisionOutcome(string run, string key, string outcome);
}
