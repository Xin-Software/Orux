namespace Orux.Core.Storage;

internal abstract class LocalCallsMap
{
    internal sealed class ToolEvidenceRow
    {
        internal string? Result { get; init; }
        internal string EvidenceAvailability { get; init; } = null!;
    }

    internal sealed class RecentCommandsRow
    {
        internal string? Settled { get; init; }
        internal int? ExitCode { get; init; }
        internal string Id { get; init; } = null!;
        internal string Status { get; init; } = null!;
        internal string Started { get; init; } = null!;
    }

    internal sealed class TranscriptRow
    {
        internal string? Result { get; init; }
        internal string? Reason { get; init; }
        internal long? Revision { get; init; }
        internal string Id { get; init; } = null!;
        internal string Prompt { get; init; } = null!;
        internal string State { get; init; } = null!;
        internal string Tools { get; init; } = null!;
        internal bool Omitted { get; init; }
        internal string Invocations { get; init; } = null!;
    }

    internal abstract object? ReadDirectUsage(string run);
    internal abstract object? ReadExecutionPressure(string run);
    internal abstract long? ReadHasCommand(string? runId, bool failedOnly);
    internal abstract long? ReadOperationUncertain(string run, string visit);
    internal abstract long? ReadRequest(string run, string call, string sessionId);
    internal abstract long? ReadSettleProcess(string run, string call);
    internal abstract object? ReadSnapshot(string run);
    internal abstract List<RecentCommandsRow> RecentCommands(string run);
    internal abstract List<ToolEvidenceRow> ToolEvidence(string run, string invocation);
    internal abstract List<TranscriptRow> Transcript(string id, string owner, string? shell);
    internal abstract int InsertAdmitLocalCall(
        string id,
        string run,
        string? visit,
        string? tool,
        string started);
    internal abstract int UpdateDispatchLocalCall(string run, string call);
    internal abstract int UpdateEndLocalCall(
        string run,
        string call,
        bool completed,
        string now,
        string? body,
        string availability);
    internal abstract int UpdateExpireEvidence(string run);
    internal abstract int UpdateInvokeServiceName(string call, string settled);
    internal abstract void InsertBeginCommand(string call, string digest);
}
