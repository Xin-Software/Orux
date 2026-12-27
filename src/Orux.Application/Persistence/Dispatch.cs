namespace Orux.Application.Persistence;

/// <summary>Reads dispatch projections.</summary>
public interface IDispatchReader
{
    /// <summary>Returns external status for external.</summary>
    List<ExternalStatusProjection> ExternalStatus(string run);
    /// <summary>Gets key by run.</summary>
    object? GetKeyByRun(string run);
    /// <summary>Gets value by run.</summary>
    object? GetValueByRun(string run);
    /// <summary>Reads external data for external input target.</summary>
    object? ReadExternalInputTarget(string run, string revision);
    /// <summary>Counts run.</summary>
    object? CountRunCallbacks(string run);
    /// <summary>Reads callbacks data for wake external.</summary>
    object? ReadWakeExternal(string id);
    /// <summary>Reads local intents data for local uncertain.</summary>
    object? ReadLocalUncertain(string run);
    /// <summary>Reads local intents data for operation uncertain.</summary>
    long? HasUncertainIntent(string run);
    /// <summary>Checks for matching run records in provider snapshots.</summary>
    long? HasRun(string run);
    /// <summary>Returns provider snapshot current for snapshot providers.</summary>
    List<ProviderSnapshotCurrentProjection> ProviderSnapshotCurrent(
        string run);
    /// <summary>Reads snapshot providers data for snapshot permits.</summary>
    object? ReadSnapshotPermits(string run, string provider);
    /// <summary>Reads local calls data for direct usage.</summary>
    object? ReadDirectUsage(string run);
    /// <summary>Reads local calls data for execution pressure.</summary>
    object? ReadExecutionPressure(string run);
    /// <summary>Requests the read has operation.</summary>
    long? ReadHasCommand(string? runId, bool failedOnly);
    /// <summary>Reads local calls data for operation uncertain.</summary>
    long? HasUncertainCall(string run, string visit);
    /// <summary>Reads local calls data for request.</summary>
    long? ReadRequest(string run, string call, string sessionId);
    /// <summary>Reads local calls data for settle process.</summary>
    long? ReadSettleProcess(string run, string call);
    /// <summary>Reads local calls data for snapshot.</summary>
    object? ReadSnapshot(string run);
    /// <summary>Returns recent commands for local calls.</summary>
    List<RecentCommandsProjection> RecentCommands(string run);
    /// <summary>Returns tool evidence for local calls.</summary>
    List<ToolEvidenceProjection> ToolEvidence(string run, string invocation);
    /// <summary>Returns transcript for local calls.</summary>
    List<TranscriptProjection> Transcript(string id, string owner, string? shell);
    /// <summary>Counts run.</summary>
    object? CountRunExternalDecisions(string run);
    /// <summary>Returns external decision for external decisions.</summary>
    ExternalDecision? Decision(
        string run,
        string key);
    /// <summary>Reads resource scopes data for scope.</summary>
    object? ReadScope(string run, string block);
    /// <summary>Returns artifact page for tool artifacts.</summary>
    List<ArtifactPageProjection> ArtifactPage(
        string run,
        string id,
        long expires,
        long offset,
        int limit);
    /// <summary>Returns artifact text for tool artifacts.</summary>
    List<string> ArtifactText(string run, string call, long expires);
    /// <summary>Reads tool artifacts data for store tool artifact.</summary>
    object? ReadStoreToolArtifact();
    /// <summary>Reads tool artifacts data for store tool artifact coalesce.</summary>
    object? ReadStoreToolArtifactCoalesce(string root);
    /// <summary>Returns tool artifacts for tool artifacts.</summary>
    List<ToolArtifactsProjection> ToolArtifacts(string run, long expires);
    /// <summary>Reads tool approvals data for tool invocations.</summary>
    object? ReadToolInvocations(string run, string after);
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
    /// <summary>Inserts external data for create external intent.</summary>
    int InsertCreateExternalIntent(
        string run,
        string key,
        string revision,
        string now);
    /// <summary>Updates external data for due external.</summary>
    int UpdateDueExternal(string runId, string due);
    /// <summary>Updates external data for external accepted.</summary>
    int UpdateExternalAccepted(string run, string id);
    /// <summary>Updates external data for external decision outcome.</summary>
    int ScheduleDecisionPoll(string run, string due);
    /// <summary>Updates external data for external ready.</summary>
    int UpdateExternalReady(string run, string value);
    /// <summary>Inserts callbacks data for wake external.</summary>
    int InsertWakeExternal(string eventArg, string run, string digest);
    /// <summary>Inserts provider snapshots data for save provider snapshot.</summary>
    int StartProviderSnapshot(string run);
    /// <summary>Deletes snapshot providers data for inherit provider snapshot.</summary>
    int DeleteInheritProviderSnapshot(string child);
    /// <summary>Inserts snapshot providers data for inherit provider snapshot.</summary>
    int InsertInheritProviderSnapshot(string run, string parent);
    /// <summary>Inserts snapshot providers data for save provider snapshot.</summary>
    int PinSnapshotProvider(string run, string provider, string revision);
    /// <summary>Inserts local calls data for admit local call.</summary>
    int InsertAdmitLocalCall(
        string id,
        string run,
        string? visit,
        string? tool,
        string started);
    /// <summary>Updates local calls data for dispatch local call.</summary>
    int UpdateDispatchLocalCall(string run, string call);
    /// <summary>Updates local calls data for end local call.</summary>
    int UpdateEndLocalCall(
        string run,
        string call,
        bool completed,
        string now,
        string? body,
        string availability);
    /// <summary>Updates local calls data for expire evidence.</summary>
    int UpdateExpireEvidence(string run);
    /// <summary>Updates local calls data for invoke service name.</summary>
    int UpdateInvokeServiceName(string call, string settled);
    /// <summary>Requests the insert begin operation.</summary>
    void InsertBeginCommand(string call, string digest);
    /// <summary>Inserts external decisions data for external decision intent.</summary>
    int InsertExternalDecisionIntent(
        string run,
        string key,
        string checkpoint,
        string digest,
        string operation);
    /// <summary>Updates external decisions data for external decision outcome.</summary>
    int RecordDecisionOutcome(string run, string key, string outcome);
    /// <summary>Inserts resource scopes data for save scope.</summary>
    int InsertSaveScope(string run, string block, string grants);
    /// <summary>Deletes tool artifacts data for store tool artifact.</summary>
    int DeleteStoreToolArtifact(long now);
    /// <summary>Inserts tool artifacts data for store tool artifact.</summary>
    int InsertStoreToolArtifact(
        string call,
        string run,
        string root,
        long expires,
        string body,
        int size);
    /// <summary>Inserts tool approvals data for stage tool approval.</summary>
    int InsertStageToolApproval(string visit, string digest);
    /// <summary>Updates tool approvals data for consume tool approval.</summary>
    int UpdateConsumeToolApproval(
        string call,
        string digest,
        string id,
        string run,
        string expires,
        string visit);
    /// <summary>Inserts process results data for settle process.</summary>
    int InsertSettleProcess(
        string call,
        string environment,
        string? workspace,
        string access,
        int? exitCode,
        string? error);
}
