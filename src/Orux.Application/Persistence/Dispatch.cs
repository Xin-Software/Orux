namespace Orux.Application.Persistence;

/// <summary>Reads dispatch projections.</summary>
public interface IDispatchReader
{
    /// <summary>Returns external status for external.</summary>
    List<ExternalStatusProjection> ExternalStatus(string run);
    /// <summary>Gets key by run.</summary>
    string? GetKeyByRun(string run);
    /// <summary>Gets value by run.</summary>
    string? GetValueByRun(string run);
    /// <summary>Reads external data for external input target.</summary>
    string? ReadExternalInputTarget(string run, string revision);
    /// <summary>Counts run.</summary>
    long CountRunCallbacks(string run);
    /// <summary>Reads callbacks data for wake external.</summary>
    string? ReadWakeExternal(string id);
    /// <summary>Reads local intents data for local uncertain.</summary>
    string? ReadLocalUncertain(string run);
    /// <summary>Reads local intents data for operation uncertain.</summary>
    bool HasUncertainIntent(string run);
    /// <summary>Checks for matching run records in provider snapshots.</summary>
    bool HasRun(string run);
    /// <summary>Returns provider snapshot current for snapshot providers.</summary>
    List<ProviderSnapshotCurrentProjection> ProviderSnapshotCurrent(
        string run);
    /// <summary>Reads snapshot providers data for snapshot permits.</summary>
    string? ReadSnapshotPermits(string run, string provider);
    /// <summary>Reads local calls data for direct usage.</summary>
    long ReadDirectUsage(string run);
    /// <summary>Reads local calls data for execution pressure.</summary>
    string? ReadExecutionPressure(string run);
    /// <summary>Has command.</summary>
    bool HasCommand(string? runId, bool failedOnly);
    /// <summary>Reads local calls data for operation uncertain.</summary>
    bool HasUncertainCall(string run, string visit);
    /// <summary>Reads local calls data for request.</summary>
    bool HasShellIntent(string run, string call, string sessionId);
    /// <summary>Reads local calls data for settle process.</summary>
    bool HasUnsettledCall(string run, string call);
    /// <summary>Reads local calls data for snapshot.</summary>
    long ReadSnapshot(string run);
    /// <summary>Returns recent commands for local calls.</summary>
    List<RecentCommandsProjection> RecentCommands(string run);
    /// <summary>Returns tool evidence for local calls.</summary>
    List<ToolEvidenceProjection> ToolEvidence(string run, string invocation);
    /// <summary>Returns transcript for local calls.</summary>
    List<TranscriptProjection> Transcript(string id, string owner, string? shell);
    /// <summary>Counts run.</summary>
    long CountRunExternalDecisions(string run);
    /// <summary>Returns external decision for external decisions.</summary>
    ExternalDecision? Decision(
        string run,
        string key);
    /// <summary>Reads resource scopes data for scope.</summary>
    string? ReadScope(string run, string block);
    /// <summary>Returns artifact page for tool artifacts.</summary>
    List<ArtifactPageProjection> ArtifactPage(
        string run,
        string id,
        long expires,
        long offset,
        int limit);
    /// <summary>Returns artifact text for tool artifacts.</summary>
    List<string> ArtifactText(string run, string call, long expires);
    /// <summary>Artifact bytes.</summary>
    long ArtifactBytes();
    /// <summary>Artifact bytes for run.</summary>
    long ArtifactBytesForRun(string root);
    /// <summary>Returns tool artifacts for tool artifacts.</summary>
    List<ToolArtifactsProjection> ToolArtifacts(string run, long expires);
    /// <summary>Reads tool approvals data for tool invocations.</summary>
    string? ReadToolInvocations(string run, string after);
    /// <summary>Returns tool invocations for tool approvals.</summary>
    List<ToolInvocationProjection> ToolInvocations(
        string run,
        string? after,
        string? start,
        int pageLimit);
}

/// <summary>Persists dispatch changes in the command transaction.</summary>
public interface IDispatchStore : IDispatchReader
{
    /// <summary>Try create intent.</summary>
    bool TryCreateIntent(
        string run,
        string key,
        string revision,
        string now);
    /// <summary>Schedule poll.</summary>
    void SchedulePoll(string runId, string due);
    /// <summary>Accept external.</summary>
    void AcceptExternal(string run, string id);
    /// <summary>Updates external data for external decision outcome.</summary>
    void ScheduleDecisionPoll(string run, string due);
    /// <summary>Set external value.</summary>
    void SetExternalValue(string run, string value);
    /// <summary>Wake external.</summary>
    void WakeExternal(string eventArg, string run, string digest);
    /// <summary>Inserts provider snapshots data for save provider snapshot.</summary>
    void StartProviderSnapshot(string run);
    /// <summary>Inserts snapshot providers data for save provider snapshot.</summary>
    void PinSnapshotProvider(string run, string provider, string revision);
    /// <summary>Admit local call.</summary>
    void AdmitLocalCall(
        string id,
        string run,
        string? visit,
        string? tool,
        string started);
    /// <summary>Dispatch local call.</summary>
    bool DispatchLocalCall(string run, string call);
    /// <summary>End local call.</summary>
    void EndLocalCall(
        string run,
        string call,
        bool completed,
        string now,
        string? body,
        string availability);
    /// <summary>Expire evidence.</summary>
    void ExpireEvidence(string run);
    /// <summary>Complete service.</summary>
    void CompleteService(string call, string settled);
    /// <summary>Bind command digest.</summary>
    void BindCommandDigest(string call, string digest);
    /// <summary>Try start decision.</summary>
    bool TryStartDecision(
        string run,
        string key,
        string checkpoint,
        string digest,
        string operation);
    /// <summary>Updates external decisions data for external decision outcome.</summary>
    void RecordDecisionOutcome(string run, string key, string outcome);
    /// <summary>Save scope.</summary>
    void SaveScope(string run, string block, string grants);
    /// <summary>Purge expired artifacts.</summary>
    void PurgeExpiredArtifacts(long now);
    /// <summary>Try store artifact.</summary>
    bool TryStoreArtifact(
        string call,
        string run,
        string root,
        long expires,
        string body,
        int size);
    /// <summary>Stage approval.</summary>
    void StageApproval(string visit, string digest);
    /// <summary>Consume approval.</summary>
    bool ConsumeApproval(
        string call,
        string digest,
        string id,
        string run,
        string expires,
        string visit);
    /// <summary>Settle process.</summary>
    int SettleProcess(
        string call,
        string environment,
        string? workspace,
        string access,
        int? exitCode,
        string? error);

    /// <summary>Replaces a child's provider pins with the parent's snapshot.</summary>
    void InheritProviderSnapshot(string parent, string child);
}
