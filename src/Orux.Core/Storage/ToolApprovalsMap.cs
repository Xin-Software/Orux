namespace Orux.Core.Storage;

internal abstract class ToolApprovalsMap
{
    internal sealed class ToolInvocationRow
    {
        internal string? RunState { get; init; }
        internal string? Visit { get; init; }
        internal string? Tool { get; init; }
        internal string? Settled { get; init; }
        internal string? Child { get; init; }
        internal string? CallKey { get; init; }
        internal string? ModelAttempt { get; init; }
        internal bool Intent { get; init; }
        internal bool Done { get; init; }
        internal bool Approved { get; init; }
        internal string Id { get; init; } = null!;
        internal string Run { get; init; } = null!;
        internal string Status { get; init; } = null!;
        internal string Started { get; init; } = null!;
        internal string EvidenceAvailability { get; init; } = null!;
        internal string Kind { get; init; } = null!;
        internal string? Workspace { get; init; }
        internal long? ExitCode { get; init; }
        internal string? Error { get; init; }
        internal string? Environment { get; init; }
        internal string Access { get; init; } = null!;
    }

    internal abstract object? ReadToolInvocations(string run, string after);
    internal abstract List<ToolInvocationRow> ToolInvocations(
        string run,
        string? after,
        string? start,
        int pageLimit);
    internal abstract int InsertStageToolApproval(string visit, string digest);
    internal abstract int UpdateConsumeToolApproval(
        string call,
        string digest,
        string id,
        string run,
        string expires,
        string visit);
}
