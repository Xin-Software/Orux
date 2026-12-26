namespace Orux.Core.Storage;

internal abstract class ExternalMap
{
    internal sealed class ExternalStatusRow
    {
        internal string? Remote { get; init; }
        internal string? Checkpoint { get; init; }
        internal string Revision { get; init; } = null!;
        internal int Polls { get; init; }
    }

    internal abstract List<ExternalStatusRow> ExternalStatus(string run);
    internal abstract object? GetKeyByRun(string run);
    internal abstract object? GetValueByRun(string run);
    internal abstract object? ReadExternalInputTarget(string run, string revision);
    internal abstract int InsertCreateExternalIntent(
        string run,
        string key,
        string revision,
        string now);
    internal abstract int UpdateDueExternal(string runId, string due);
    internal abstract int UpdateExternalAccepted(string run, string id);
    internal abstract int UpdateExternalDecisionOutcome(string run, string due);
    internal abstract int UpdateExternalReady(string run, string value);
}
