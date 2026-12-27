namespace Orux.Application.Persistence;

/// <summary>Reads brain projections.</summary>
public interface IBrainReader
{
    /// <summary>Reads brain install data for reserve brain setup.</summary>
    object? ReadReserveBrainSetup();
    /// <summary>Reads brain config data for config.</summary>
    BrainConfig? Config();
    /// <summary>Checks the recorded permission.</summary>
    List<PermitsProjection> Permits(string brain, string? version, long offset);
    /// <summary>Returns activation for brain inbox.</summary>
    List<BrainReceipt> Activation(string run);
    /// <summary>Returns brain history for brain inbox.</summary>
    List<BrainReceipt> BrainHistory(string thread, string? eventId);
    /// <summary>Returns brain status for brain inbox.</summary>
    List<BrainStatusProjection> BrainStatus();
    /// <summary>Returns discovery progress for brain inbox.</summary>
    List<DiscoveryProgressProjection> DiscoveryProgress(string item);
    /// <summary>Gets attempts by event.</summary>
    object? GetAttemptsByEvent(string id);
    /// <summary>Gets remember by event.</summary>
    object? GetRememberByEvent(string id);
    /// <summary>Gets thread by event.</summary>
    object? GetThreadByEvent(string? brainEvent);
    /// <summary>Returns integration stimulus for brain inbox.</summary>
    IEnumerable<IntegrationStimulusProjection> IntegrationStimulus(
        string conversationId,
        int limit);
    /// <summary>Returns next brain activation for brain inbox.</summary>
    List<BrainReceipt> NextBrainActivation();
    /// <summary>Returns next brain activation event for brain inbox.</summary>
    List<BrainReceipt> NextBrainActivationEvent();
    /// <summary>Reads brain inbox data for can compare effort.</summary>
    long? ReadCanCompareEffort(string? runId, string eventId);
    /// <summary>Reads brain inbox data for check source.</summary>
    long? ReadCheckSource(string grant);
    /// <summary>Reads brain inbox data for check source thread.</summary>
    long? ReadCheckSourceThread(string conversationId, string text);
    /// <summary>Reads brain inbox data for command profile.</summary>
    object? ReadCommandProfile(string run);
    /// <summary>Reads brain inbox data for effort for.</summary>
    object? ReadEffortFor(string run);
    /// <summary>Reads brain inbox data for held work.</summary>
    object? ReadHeldWork();
    /// <summary>Reads brain inbox data for held work count.</summary>
    object? ReadHeldWorkCount();
    /// <summary>Reads brain inbox data for improvement evidence.</summary>
    object? ReadImprovementEvidence(string reference);
    /// <summary>Reads brain inbox data for instructions for.</summary>
    long? ReadInstructionsFor(string run);
    /// <summary>Reads brain inbox data for last working.</summary>
    long? ReadLastWorking(string sessionId);
    /// <summary>Reads brain inbox data for procedure authority.</summary>
    object? ReadProcedureAuthority(string run, string sessionId);
    /// <summary>Reads brain inbox data for record recall.</summary>
    object? ReadRecordRecall(string runId);
    /// <summary>Reads brain inbox data for refresh stimuli.</summary>
    long? ReadRefreshStimuli(bool hold);
    /// <summary>Reads brain inbox data for refresh stimuli state.</summary>
    long? ReadRefreshStimuliState();
    /// <summary>Reads brain inbox data for reject brain event.</summary>
    object? ReadCurrentEvent();
    /// <summary>Reads brain inbox data for reject brain event event.</summary>
    object? ReadFailedEvent();
    /// <summary>Reads brain inbox data for request interest.</summary>
    long? ReadRequestInterest(string origin, string? runId);
    /// <summary>Reads brain inbox data for resource pressure.</summary>
    object? ReadResourcePressure();
    /// <summary>Reads brain inbox data for resource pressure count.</summary>
    object? ReadResourcePressureCount();
    /// <summary>Reads brain inbox data for wake deferred.</summary>
    long? ReadWakeDeferred(string now);
    /// <summary>Returns receive brain message for brain inbox.</summary>
    List<BrainReceipt> ReceiveBrainMessage(string eventId);
    /// <summary>Returns recent work for brain inbox.</summary>
    List<RecentWorkProjection> RecentWork(string current, string profile);
    /// <summary>Records promise.</summary>
    List<BrainReceipt> RecordPromise(string eventArg);
    /// <summary>Returns brain resources for brain origins.</summary>
    List<BrainResourcesProjection> BrainResources(
        string? eventArg,
        string? item,
        string? id,
        string? layer,
        string? cursor);
    /// <summary>Finds initiator.</summary>
    List<FindInitiatorProjection> FindInitiator(string run);
    /// <summary>Requests the read begin operation.</summary>
    long? ReadBeginCommand(string run, string digest);
    /// <summary>Reads brain origins data for budget progress.</summary>
    object? ReadBudgetProgress(string eventId, string? runId);
    /// <summary>Reads brain origins data for admit operating.</summary>
    string? ReadAdmitOperating(string root);
    /// <summary>Gets decision by run.</summary>
    string? GetDecisionByRun(string? runId);
    /// <summary>Reads brain origins data for reject brain event.</summary>
    long? HasDecisionCheckpoint(string id);
}

/// <summary>Persists brain changes in the command transaction.</summary>
public interface IBrainStore : IBrainReader
{
    /// <summary>Deletes brain install data for configure brain.</summary>
    int DeleteConfigureBrain();
    /// <summary>Inserts brain install data for reserve brain setup.</summary>
    int InsertReserveBrainSetup();
    /// <summary>Inserts brain config data for store brain.</summary>
    int Save(BrainConfig config);
    /// <summary>Deletes brain permits data for permit task.</summary>
    int DeletePermitTask(string brain, string workflow, string version);
    /// <summary>Inserts brain permits data for permit task.</summary>
    int InsertPermitTask(
        string brain,
        string workflow,
        string version,
        string? environment,
        string? revision,
        long? expires);
    /// <summary>Inserts brain inbox data for consolidate.</summary>
    int InsertConsolidate(string eventArg, string message, string created);
    /// <summary>Inserts brain inbox data for queue review.</summary>
    int InsertQueueReview(
        string eventArg,
        string thread,
        string message,
        string created);
    /// <summary>Inserts brain inbox data for receive brain message.</summary>
    int InsertReceiveBrainMessage(
        string eventArg,
        string thread,
        string message,
        bool remember,
        string created);
    /// <summary>Updates brain inbox data for attach activation.</summary>
    int UpdateAttachActivation(string run, string? brainEvent);
    /// <summary>Updates brain inbox data for await allowance.</summary>
    int UpdateAwaitAllowance(string runId, string wake);
    /// <summary>Updates brain inbox data for capacity changed.</summary>
    int UpdateCapacityChanged();
    /// <summary>Updates brain inbox data for claim discovery.</summary>
    int UpdateClaimDiscovery(
        string run,
        string item,
        string? brainEvent,
        string now);
    /// <summary>Updates brain inbox data for close experiment.</summary>
    int UpdateCloseExperiment(string reference, string? reply, string? reason);
    /// <summary>Updates brain inbox data for commit disposition.</summary>
    int UpdateCommitDisposition(
        string state,
        string? reply,
        string? reason,
        string? wake,
        string eventId);
    /// <summary>Updates brain inbox data for complete discovery.</summary>
    int UpdateCompleteDiscovery(string run, string state);
    /// <summary>Updates brain inbox data for notify subscribers.</summary>
    int UpdateNotifySubscribers(string run, string now);
    /// <summary>Updates brain inbox data for queue experiment.</summary>
    int UpdateQueueExperiment(string reference);
    /// <summary>Updates brain inbox data for record recall.</summary>
    int UpdateRecordRecall(string runId, string sources);
    /// <summary>Updates brain inbox data for refresh stimuli.</summary>
    int UpdateRefreshStimuli(bool hold);
    /// <summary>Updates brain inbox data for reject brain event.</summary>
    int UpdateRejectBrainEvent(string state, string reason, string id);
    /// <summary>Updates brain inbox data for release promise.</summary>
    int UpdateReleasePromise(string review, string reconsider);
    /// <summary>Updates brain inbox data for retry review.</summary>
    int UpdateRetryReview(string id, string reason, string wake);
    /// <summary>Updates brain inbox data for save candidate.</summary>
    int UpdateSaveCandidate(string id, string reply);
    /// <summary>Updates brain inbox data for settle decision.</summary>
    int UpdateSettleDecision(string eventId, string runId);
    /// <summary>Updates brain inbox data for wake deferred.</summary>
    int UpdateWakeDeferred(string now);
    /// <summary>Inserts brain origins data for attach activation.</summary>
    int InsertAttachActivation(string run, string? eventArg);
    /// <summary>Deletes brain origins data for commit disposition.</summary>
    void DeleteCommitDisposition(string runId);
    /// <summary>Inserts brain origins data for save decision.</summary>
    int InsertSaveDecision(string eventId, string? runId, string decision);
}
