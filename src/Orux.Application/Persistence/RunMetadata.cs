namespace Orux.Application.Persistence;

/// <summary>Reads run metadata projections.</summary>
public interface IRunMetadataReader
{
    /// <summary>Returns protects provider for runs.</summary>
    bool ProtectsProvider(string name);
    /// <summary>Returns admission receipt for runs.</summary>
    List<AdmissionReceiptProjection> AdmissionReceipt(string child, string parent);
    /// <summary>Returns checkout tree for runs.</summary>
    List<CheckoutTreeProjection> CheckoutTree(string root);
    /// <summary>Returns current work for runs.</summary>
    List<CurrentWorkProjection> CurrentWork(string run, string? id);
    /// <summary>Returns execution for runs.</summary>
    List<ExecutionProjection> Execution(string id);
    /// <summary>Returns executions for runs.</summary>
    List<ExecutionsProjection> Executions(
        string owner,
        long cursor,
        string? workflow,
        string? status,
        int pageLimit);
    /// <summary>Returns expire executions for runs.</summary>
    List<ExpireExecutionsProjection> ExpireExecutionsRuns(string cutoff);
    /// <summary>Gets owner by identifier.</summary>
    string? GetOwnerById(string parent);
    /// <summary>Gets prompt by identifier.</summary>
    string? GetPromptById(string run);
    /// <summary>Gets record revision by identifier.</summary>
    long? GetRecordRevisionById(string run);
    /// <summary>Gets session by identifier.</summary>
    string? GetSessionById(string id);
    /// <summary>Gets state by identifier.</summary>
    string? GetStateById(string run);
    /// <summary>Gets updated by identifier.</summary>
    string? GetUpdatedById(string runId);
    /// <summary>Gets version by identifier.</summary>
    string? GetVersionById(string run);
    /// <summary>Gets workflow by identifier.</summary>
    string? GetWorkflowById(string run);
    /// <summary>Returns history for runs.</summary>
    List<HistoryProjection> History(string owner, string workflow, int limit);
    /// <summary>Reads runs data for executions.</summary>
    long? ReadExecutions(string owner, string after);
    /// <summary>Owns run.</summary>
    bool OwnsRun(string run, string owner);
    /// <summary>Reads runs data for issue.</summary>
    string? ReadIssue(string run);
    /// <summary>Reads runs data for objective progress.</summary>
    long? ReadObjectiveProgress(string run);
    /// <summary>Reads runs data for receive event.</summary>
    string? ReadReceiveEventRuns(string run);
    /// <summary>Reads runs data for remaining age.</summary>
    string? ReadRemainingAge(string runId);
    /// <summary>Reads runs data for workspace.</summary>
    string? ReadWorkspace(string run);
    /// <summary>Finds source run.</summary>
    bool FindSourceRun(string owner, string run);
    /// <summary>Records change.</summary>
    ExecutionRecordChange? RecordChange(string run, string owner);
    /// <summary>Resolves environment.</summary>
    List<ResolveEnvironmentProjection> ResolveEnvironment(string id);
    /// <summary>Returns selected workspace for runs.</summary>
    List<SelectedWorkspaceProjection> SelectedWorkspace(string id);
    /// <summary>Returns session queue changed for runs.</summary>
    List<string> SessionQueueChanged(string run);
    /// <summary>Gets revision by run.</summary>
    string? GetRevisionByRun(string id);
    /// <summary>Gets reason by run.</summary>
    string? GetReasonByRun(string id);
    /// <summary>Reads runs data for tree activity charges.</summary>
    long ReadTreeActivityCharges(string ancestor);
    /// <summary>Checks for external failures in runs.</summary>
    bool HasExternalFailures(string id);
    /// <summary>Checks for remote cancellations in runs.</summary>
    bool HasRemoteCancellations(string id);
    /// <summary>Gets checkpoint by run.</summary>
    string? GetCheckpointByRun(string id);
    /// <summary>Returns execution pressure for runs.</summary>
    List<PinnedLimitsProjection> ExecutionPressureRuns(string id);
}

/// <summary>Persists run metadata changes in the command transaction.</summary>
public interface IRunMetadataStore : IRunMetadataReader
{
    /// <summary>Assign session.</summary>
    void AssignSession(string root, string session);
    /// <summary>Replaces checkpoint.</summary>
    void ReplaceCheckpoint(string run, string checkpointAt);
    /// <summary>Replaces reason.</summary>
    void ReplaceReason(string run, string reason);
    /// <summary>Returns try set reason for runs.</summary>
    int TrySetReason(string run, string reason);
    /// <summary>Returns clear quiet for runs.</summary>
    void ClearQuiet(string id);
    /// <summary>Marks quiet.</summary>
    void MarkQuiet(string id);
    /// <summary>Returns charge activation for runs.</summary>
    void ChargeActivation(string id);
    /// <summary>Marks external failure.</summary>
    void MarkExternalFailure(string id);
    /// <summary>Marks remote cancelled.</summary>
    void MarkRemoteCancelled(string id);
    /// <summary>Sets remote checkpoint.</summary>
    void SetRemoteCheckpoint(string id, string? checkpoint);
    /// <summary>Pins execution limits.</summary>
    void PinExecutionLimits(string id, int calls, int tools, int activities);
    /// <summary>Release dispatch.</summary>
    void ReleaseDispatch(string run);
    /// <summary>Claim dispatch.</summary>
    void ClaimDispatch(string run);
}
