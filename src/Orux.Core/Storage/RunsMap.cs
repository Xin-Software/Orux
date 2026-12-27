namespace Orux.Core.Storage;

/// <summary>Defines storage operations for runs.</summary>
public abstract class RunsMap
{
    /// <summary>Counts published definitions, active runs and pending questions.</summary>
    public sealed class Status
    {
        /// <summary>Gets the published.</summary>
        public long Published { get; init; }
        /// <summary>Gets the active.</summary>
        public long Active { get; init; }
        /// <summary>Gets the pending.</summary>
        public long Pending { get; init; }
    }

    /// <summary>Returns protects provider for runs.</summary>
    public abstract bool ProtectsProvider(string name);
    /// <summary>Projects current work data from runs.</summary>
    public sealed class CurrentWorkRow
    {
        /// <summary>Gets the state.</summary>
        public string State { get; init; } = null!;
        /// <summary>Indicates whether pending applies.</summary>
        public bool Pending { get; init; }
    }

    /// <summary>Projects run data from runs.</summary>
    public sealed class RunRow
    {
        /// <summary>Gets the result.</summary>
        public string? Result { get; init; }
        /// <summary>Gets the session.</summary>
        public string? Session { get; init; }
        /// <summary>Gets the outcome.</summary>
        public string? Outcome { get; init; }
        /// <summary>Gets the record identifier.</summary>
        public string Id { get; init; } = null!;
        /// <summary>Gets the workflow.</summary>
        public string Workflow { get; init; } = null!;
        /// <summary>Gets the version.</summary>
        public string Version { get; init; } = null!;
        /// <summary>Gets the state.</summary>
        public string State { get; init; } = null!;
        /// <summary>Gets the created.</summary>
        public string Created { get; init; } = null!;
        /// <summary>Gets the external identifier.</summary>
        public string ExternalId { get; init; } = null!;
        /// <summary>Gets the external revision.</summary>
        public string ExternalRevision { get; init; } = null!;
        /// <summary>Gets the external polls.</summary>
        public int ExternalPolls { get; init; }
        /// <summary>Gets the prompt.</summary>
        public string Prompt { get; init; } = null!;
        /// <summary>Indicates whether omitted applies.</summary>
        public bool Omitted { get; init; }
    }

    /// <summary>Projects history data from runs.</summary>
    public sealed class HistoryRow
    {
        /// <summary>Gets the record identifier.</summary>
        public string Id { get; init; } = null!;
        /// <summary>Gets the state.</summary>
        public string State { get; init; } = null!;
    }

    /// <summary>Projects executions data from runs.</summary>
    public sealed class ExecutionsRow
    {
        /// <summary>Gets the record identifier.</summary>
        public string Id { get; init; } = null!;
        /// <summary>Gets the size.</summary>
        public long Size { get; init; }
    }

    /// <summary>Projects execution data from runs.</summary>
    public sealed class ExecutionRow
    {
        /// <summary>Gets the checkpoint at.</summary>
        public string? CheckpointAt { get; init; }
        /// <summary>Gets the parent.</summary>
        public string? Parent { get; init; }
        /// <summary>Gets the visit.</summary>
        public string? Visit { get; init; }
        /// <summary>Gets the updated.</summary>
        public string Updated { get; init; } = null!;
    }

    /// <summary>Projects record change data from runs.</summary>
    public sealed class RecordChangeRow
    {
        /// <summary>Gets the record revision.</summary>
        public long RecordRevision { get; init; }
        /// <summary>Gets the state.</summary>
        public string State { get; init; } = null!;
    }

    /// <summary>Projects selected workspace data from runs.</summary>
    public sealed class SelectedWorkspaceRow
    {
        /// <summary>Gets the holder.</summary>
        public string? Holder { get; init; }
        /// <summary>Gets the environment.</summary>
        public string? Environment { get; init; }
        /// <summary>Gets the workspace.</summary>
        public string Workspace { get; init; } = null!;
        /// <summary>Gets the revision.</summary>
        public string Revision { get; init; } = null!;
    }

    /// <summary>Projects admission receipt data from runs.</summary>
    public sealed class AdmissionReceiptRow
    {
        /// <summary>Gets the parent session.</summary>
        public string? ParentSession { get; init; }
        /// <summary>Gets the session.</summary>
        public string Session { get; init; } = null!;
        /// <summary>Gets the version.</summary>
        public string Version { get; init; } = null!;
    }

    /// <summary>Projects resolve environment data from runs.</summary>
    public sealed class ResolveEnvironmentRow
    {
        /// <summary>Gets the session.</summary>
        public string Session { get; init; } = null!;
        /// <summary>Gets the environment.</summary>
        public string Environment { get; init; } = null!;
        /// <summary>Gets the revision.</summary>
        public string Revision { get; init; } = null!;
    }

    /// <summary>Projects checkout tree data from runs.</summary>
    public sealed class CheckoutTreeRow
    {
        /// <summary>Gets the record identifier.</summary>
        public string Id { get; init; } = null!;
        /// <summary>Gets the state.</summary>
        public string State { get; init; } = null!;
        /// <summary>Indicates whether quiet applies.</summary>
        public bool Quiet { get; init; }
        /// <summary>Indicates whether busy applies.</summary>
        public bool Busy { get; init; }
    }

    /// <summary>Projects expire executions data from runs.</summary>
    public sealed class ExpireExecutionsRow
    {
        /// <summary>Gets the record identifier.</summary>
        public string Id { get; init; } = null!;
        /// <summary>Gets the state.</summary>
        public string State { get; init; } = null!;
    }

    /// <summary>Projects prior data from runs.</summary>
    public sealed class PriorRow
    {
        /// <summary>Gets the record identifier.</summary>
        public string Id { get; init; } = null!;
        /// <summary>Gets the fingerprint.</summary>
        public string Fingerprint { get; init; } = null!;
    }

    /// <summary>Returns admission receipt for runs.</summary>
    public abstract List<AdmissionReceiptRow> AdmissionReceipt(string child, string parent);
    /// <summary>Returns checkout tree for runs.</summary>
    public abstract List<CheckoutTreeRow> CheckoutTree(string root);
    /// <summary>Returns claim for runs.</summary>
    public abstract List<RunRow> Claim(bool foreground, bool? discovery, bool allowStart);
    /// <summary>Returns count for runs.</summary>
    public abstract long Count();
    /// <summary>Returns current work for runs.</summary>
    public abstract List<CurrentWorkRow> CurrentWork(string run, string? id);
    /// <summary>Returns due external for runs.</summary>
    public abstract List<RunRow> DueExternal(string due);
    /// <summary>Returns execution for runs.</summary>
    public abstract List<ExecutionRow> Execution(string id);
    /// <summary>Returns executions for runs.</summary>
    public abstract List<ExecutionsRow> Executions(
        string owner,
        long cursor,
        string? workflow,
        string? status,
        int pageLimit);
    /// <summary>Returns expire executions for runs.</summary>
    public abstract List<ExpireExecutionsRow> ExpireExecutions(string cutoff);
    /// <summary>Returns get for runs.</summary>
    public abstract List<RunRow> Get(string id, string owner);
    /// <summary>Gets owner by identifier.</summary>
    public abstract object? GetOwnerById(string parent);
    /// <summary>Gets prompt by identifier.</summary>
    public abstract object? GetPromptById(string run);
    /// <summary>Gets record revision by identifier.</summary>
    public abstract object? GetRecordRevisionById(string run);
    /// <summary>Gets session by identifier.</summary>
    public abstract object? GetSessionById(string id);
    /// <summary>Gets state by identifier.</summary>
    public abstract object? GetStateById(string run);
    /// <summary>Gets updated by identifier.</summary>
    public abstract object? GetUpdatedById(string runId);
    /// <summary>Gets version by identifier.</summary>
    public abstract object? GetVersionById(string run);
    /// <summary>Gets workflow by identifier.</summary>
    public abstract object? GetWorkflowById(string run);
    /// <summary>Returns history for runs.</summary>
    public abstract List<HistoryRow> History(string owner, string workflow, int limit);
    /// <summary>Returns list for runs.</summary>
    public abstract List<RunRow> List(string owner);
    /// <summary>Returns prior for runs.</summary>
    public abstract List<PriorRow> Prior(string owner, string key);
    /// <summary>Reads runs data for check admission.</summary>
    public abstract object? ReadCheckAdmission();
    /// <summary>Reads runs data for executions.</summary>
    public abstract object? ReadExecutions(string owner, string after);
    /// <summary>Reads runs data for get usage.</summary>
    public abstract long? ReadGetUsage(string run, string owner);
    /// <summary>Reads runs data for issue.</summary>
    public abstract object? ReadIssue(string run);
    /// <summary>Reads runs data for objective progress.</summary>
    public abstract object? ReadObjectiveProgress(string run);
    /// <summary>Reads runs data for receive event.</summary>
    public abstract object? ReadReceiveEvent(string run);
    /// <summary>Reads runs data for remaining age.</summary>
    public abstract object? ReadRemainingAge(string runId);
    /// <summary>Reads runs data for run capacity reached.</summary>
    public abstract object? ReadRunCapacityReached();
    /// <summary>Reads runs data for status.</summary>
    public abstract long? ReadStatus(string root);
    /// <summary>Reads runs data for workspace.</summary>
    public abstract object? ReadWorkspace(string run);
    /// <summary>Finds source run.</summary>
    public abstract long? FindSourceRun(string owner, string run);
    /// <summary>Records change.</summary>
    public abstract List<RecordChangeRow> RecordChange(string run, string owner);
    /// <summary>Resolves environment.</summary>
    public abstract List<ResolveEnvironmentRow> ResolveEnvironment(string id);
    /// <summary>Returns running recoveries for runs.</summary>
    public abstract List<RunRow> RunningRecoveries();
    /// <summary>Returns selected workspace for runs.</summary>
    public abstract List<SelectedWorkspaceRow> SelectedWorkspace(string id);
    /// <summary>Returns session queue changed for runs.</summary>
    public abstract List<string> SessionQueueChanged(string run);
    /// <summary>Returns suspended for runs.</summary>
    public abstract List<RunRow> Suspended();
    /// <summary>Inserts runs data for run.</summary>
    public abstract int InsertRun(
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
    /// <summary>Updates runs data for assign child context.</summary>
    public abstract int UpdateAssignChildContext(string root, string session);
    /// <summary>Updates runs data for change.</summary>
    public abstract int UpdateChange(string id, string state, string? result, string updated);
    /// <summary>Replaces checkpoint.</summary>
    public abstract int ReplaceCheckpoint(string run, string checkpointAt);
    /// <summary>Updates runs data for record revision.</summary>
    public abstract int UpdateRecordRevision(string run);
    /// <summary>Gets revision by run.</summary>
    public abstract string? GetRevisionByRun(string id);
    /// <summary>Updates runs data for record environments.</summary>
    public abstract int UpdateRecordEnvironments(string revision, string previous);
    /// <summary>Gets reason by run.</summary>
    public abstract string? GetReasonByRun(string id);
    /// <summary>Returns completion reason for runs.</summary>
    public abstract string? CompletionReason(string id, string state);
    /// <summary>Replaces reason.</summary>
    public abstract void ReplaceReason(string run, string reason);
    /// <summary>Returns try set reason for runs.</summary>
    public abstract int TrySetReason(string run, string reason);
    /// <summary>Returns clear quiet for runs.</summary>
    public abstract void ClearQuiet(string id);
    /// <summary>Marks quiet.</summary>
    public abstract void MarkQuiet(string id);
    /// <summary>Reads runs data for tree activity charges.</summary>
    public abstract long ReadTreeActivityCharges(string ancestor);
    /// <summary>Returns charge activation for runs.</summary>
    public abstract void ChargeActivation(string id);
    /// <summary>Checks for external failures in runs.</summary>
    public abstract long? HasExternalFailures(string id);
    /// <summary>Checks for remote cancellations in runs.</summary>
    public abstract long? HasRemoteCancellations(string id);
    /// <summary>Marks external failure.</summary>
    public abstract void MarkExternalFailure(string id);
    /// <summary>Marks remote cancelled.</summary>
    public abstract void MarkRemoteCancelled(string id);
    /// <summary>Gets checkpoint by run.</summary>
    public abstract string? GetCheckpointByRun(string id);
    /// <summary>Sets remote checkpoint.</summary>
    public abstract void SetRemoteCheckpoint(string id, string? checkpoint);
    /// <summary>Provides pinned limits operations.</summary>
    public sealed class PinnedLimits
    {
        /// <summary>Gets the calls.</summary>
        public int Calls { get; init; }
        /// <summary>Gets the tools.</summary>
        public int Tools { get; init; }
        /// <summary>Gets the activities.</summary>
        public int Activities { get; init; }
    }

    /// <summary>Returns execution pressure for runs.</summary>
    public abstract List<PinnedLimits> ExecutionPressure(string id);
    /// <summary>Pins execution limits.</summary>
    public abstract void PinExecutionLimits(string id, int calls, int tools, int activities);
}
