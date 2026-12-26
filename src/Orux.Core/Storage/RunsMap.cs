namespace Orux.Core.Storage;

internal abstract class RunsMap
{
    internal sealed class Status
    {
        internal long Published { get; init; }
        internal long Active { get; init; }
        internal long Pending { get; init; }
    }

    internal abstract bool ProtectsProvider(string name);
    internal sealed class CurrentWorkRow
    {
        internal string State { get; init; } = null!;
        internal bool Pending { get; init; }
    }

    internal sealed class RunRow
    {
        internal string? Result { get; init; }
        internal string? Session { get; init; }
        internal string? Outcome { get; init; }
        internal string Id { get; init; } = null!;
        internal string Workflow { get; init; } = null!;
        internal string Version { get; init; } = null!;
        internal string State { get; init; } = null!;
        internal string Created { get; init; } = null!;
        internal string ExternalId { get; init; } = null!;
        internal string ExternalRevision { get; init; } = null!;
        internal int ExternalPolls { get; init; }
        internal string Prompt { get; init; } = null!;
        internal bool Omitted { get; init; }
    }

    internal sealed class HistoryRow
    {
        internal string Id { get; init; } = null!;
        internal string State { get; init; } = null!;
    }

    internal sealed class ExecutionsRow
    {
        internal string Id { get; init; } = null!;
        internal long Size { get; init; }
    }

    internal sealed class ExecutionRow
    {
        internal string? CheckpointAt { get; init; }
        internal string? Parent { get; init; }
        internal string? Visit { get; init; }
        internal string Updated { get; init; } = null!;
    }

    internal sealed class RecordChangeRow
    {
        internal long RecordRevision { get; init; }
        internal string State { get; init; } = null!;
    }

    internal sealed class SelectedWorkspaceRow
    {
        internal string? Holder { get; init; }
        internal string? Environment { get; init; }
        internal string Workspace { get; init; } = null!;
        internal string Revision { get; init; } = null!;
    }

    internal sealed class AdmissionReceiptRow
    {
        internal string? ParentSession { get; init; }
        internal string Session { get; init; } = null!;
        internal string Version { get; init; } = null!;
    }

    internal sealed class ResolveEnvironmentRow
    {
        internal string Session { get; init; } = null!;
        internal string Environment { get; init; } = null!;
        internal string Revision { get; init; } = null!;
    }

    internal sealed class CheckoutTreeRow
    {
        internal string Id { get; init; } = null!;
        internal string State { get; init; } = null!;
        internal bool Quiet { get; init; }
        internal bool Busy { get; init; }
    }

    internal sealed class ExpireExecutionsRow
    {
        internal string Id { get; init; } = null!;
        internal string State { get; init; } = null!;
    }

    internal sealed class PriorRow
    {
        internal string Id { get; init; } = null!;
        internal string Fingerprint { get; init; } = null!;
    }

    internal abstract List<AdmissionReceiptRow> AdmissionReceipt(string child, string parent);
    internal abstract List<CheckoutTreeRow> CheckoutTree(string root);
    internal abstract List<RunRow> Claim(bool foreground, bool? discovery, bool allowStart);
    internal abstract long Count();
    internal abstract List<CurrentWorkRow> CurrentWork(string run, string? id);
    internal abstract List<RunRow> DueExternal(string due);
    internal abstract List<ExecutionRow> Execution(string id);
    internal abstract List<ExecutionsRow> Executions(
        string owner,
        long cursor,
        string? workflow,
        string? status,
        int pageLimit);
    internal abstract List<ExpireExecutionsRow> ExpireExecutions(string cutoff);
    internal abstract List<RunRow> Get(string id, string owner);
    internal abstract object? GetOwnerById(string parent);
    internal abstract object? GetPromptById(string run);
    internal abstract object? GetRecordRevisionById(string run);
    internal abstract object? GetSessionById(string id);
    internal abstract object? GetStateById(string run);
    internal abstract object? GetUpdatedById(string runId);
    internal abstract object? GetVersionById(string run);
    internal abstract object? GetWorkflowById(string run);
    internal abstract List<HistoryRow> History(string owner, string workflow, int limit);
    internal abstract List<RunRow> List(string owner);
    internal abstract List<PriorRow> Prior(string owner, string key);
    internal abstract object? ReadCheckAdmission();
    internal abstract object? ReadExecutions(string owner, string after);
    internal abstract long? ReadGetUsage(string run, string owner);
    internal abstract object? ReadIssue(string run);
    internal abstract object? ReadObjectiveProgress(string run);
    internal abstract object? ReadReceiveEvent(string run);
    internal abstract object? ReadRemainingAge(string runId);
    internal abstract object? ReadRunCapacityReached();
    internal abstract long? ReadStatus(string root);
    internal abstract object? ReadWorkspace(string run);
    internal abstract long? FindSourceRun(string owner, string run);
    internal abstract List<RecordChangeRow> RecordChange(string run, string owner);
    internal abstract List<ResolveEnvironmentRow> ResolveEnvironment(string id);
    internal abstract List<RunRow> RunningRecoveries();
    internal abstract List<SelectedWorkspaceRow> SelectedWorkspace(string id);
    internal abstract List<string> SessionQueueChanged(string run);
    internal abstract List<RunRow> Suspended();
    internal abstract int InsertRun(
        string id,
        string owner,
        string inputKey,
        string workflow,
        string version,
        string prompt,
        string created,
        string? session,
        string fingerprint,
        string? policy);
    internal abstract int UpdateAssignChildContext(string root, string session);
    internal abstract int UpdateChange(string id, string state, string? result, string updated);
    internal abstract int ReplaceCheckpoint(string run, string checkpointAt);
    internal abstract int UpdateRecordRevision(string run);
    internal abstract string? GetRevisionByRun(string id);
    internal abstract int UpdateRecordEnvironments(string revision, string previous);
    internal abstract string? GetReasonByRun(string id);
    internal abstract string? CompletionReason(string id, string state);
    internal abstract void ReplaceReason(string run, string reason);
    internal abstract int TrySetReason(string run, string reason);
    internal abstract void ClearQuiet(string id);
    internal abstract void MarkQuiet(string id);
    internal abstract long ReadTreeActivityCharges(string ancestor);
    internal abstract void ChargeActivation(string id);
    internal abstract long? HasExternalFailures(string id);
    internal abstract long? HasRemoteCancellations(string id);
    internal abstract void MarkExternalFailure(string id);
    internal abstract void MarkRemoteCancelled(string id);
    internal abstract string? GetCheckpointByRun(string id);
    internal abstract void SetRemoteCheckpoint(string id, string? checkpoint);
    internal sealed class PinnedLimits
    {
        internal int Calls { get; init; }
        internal int Tools { get; init; }
        internal int Activities { get; init; }
    }

    internal abstract List<PinnedLimits> ExecutionPressure(string id);
    internal abstract void PinExecutionLimits(string id, int calls, int tools, int activities);
}
