namespace Orux.Core.Storage;

internal abstract class BrainOriginsMap
{
    internal sealed class BrainResourcesRow
    {
        internal string? Environment { get; init; }
        internal string? Revision { get; init; }
        internal string? Parent { get; init; }
        internal string? Item { get; init; }
        internal string Id { get; init; } = null!;
        internal string Workflow { get; init; } = null!;
        internal string Version { get; init; } = null!;
        internal string State { get; init; } = null!;
        internal string Created { get; init; } = null!;
        internal string Updated { get; init; } = null!;
        internal string Run { get; init; } = null!;
        internal string Event { get; init; } = null!;
        internal string Layer { get; init; } = null!;
    }

    internal sealed class FindInitiatorRow
    {
        internal string Event { get; init; } = null!;
        internal string Run { get; init; } = null!;
    }

    internal abstract List<BrainResourcesRow> BrainResources(
        string? eventArg,
        string? item,
        string? id,
        string? layer,
        string? cursor);
    internal abstract List<FindInitiatorRow> FindInitiator(string run);
    internal abstract long? ReadBeginCommand(string run, string digest);
    internal abstract object? ReadBudgetProgress(string eventId, string? runId);
    internal abstract int InsertAttachActivation(string run, string? eventArg);
    internal abstract string? ReadAdmitOperating(string root);
    internal abstract string? GetDecisionByRun(string? runId);
    internal abstract long? ReadRejectBrainEvent(string id);
    internal abstract void DeleteCommitDisposition(string runId);
    internal abstract int InsertSaveDecision(string eventId, string? runId, string decision);
}
