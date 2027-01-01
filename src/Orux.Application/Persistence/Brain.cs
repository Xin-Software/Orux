namespace Orux.Application.Persistence;

/// <summary>Reads brain projections.</summary>
public interface IBrainReader
{
    /// <summary>Reads brain install data for reserve brain setup.</summary>
    string? ReadReserveBrainSetup();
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
    long? GetAttemptsByEvent(string id);
    /// <summary>Gets remember by event.</summary>
    long? GetRememberByEvent(string id);
    /// <summary>Gets thread by event.</summary>
    string? GetThreadByEvent(string? brainEvent);
    /// <summary>Returns integration stimulus for brain inbox.</summary>
    IEnumerable<IntegrationStimulusProjection> IntegrationStimulus(
        string conversationId,
        int limit);
    /// <summary>Returns next brain activation for brain inbox.</summary>
    List<BrainReceipt> NextBrainActivation();
    /// <summary>Returns next brain activation event for brain inbox.</summary>
    List<BrainReceipt> NextBrainActivationEvent();
    /// <summary>Can compare effort.</summary>
    bool CanCompareEffort(string? runId, string eventId);
    /// <summary>Reads brain inbox data for check source.</summary>
    bool AtGrantCapacity(string grant);
    /// <summary>Reads brain inbox data for check source thread.</summary>
    bool HasPendingMessage(string conversationId, string text);
    /// <summary>Reads brain inbox data for command profile.</summary>
    string? ReadCommandProfile(string run);
    /// <summary>Reads brain inbox data for effort for.</summary>
    string? ReadEffortFor(string run);
    /// <summary>Reads brain inbox data for held work.</summary>
    long ReadHeldWork();
    /// <summary>Reads brain inbox data for held work count.</summary>
    long ReadHeldWorkCount();
    /// <summary>Reads brain inbox data for improvement evidence.</summary>
    string? ReadImprovementEvidence(string reference);
    /// <summary>Returns the brain event for a root run or its child.</summary>
    string? BrainEventFor(string run);
    /// <summary>Reads brain inbox data for last working.</summary>
    bool HasHandledEvent(string sessionId);
    /// <summary>Reads brain inbox data for procedure authority.</summary>
    string? ReadProcedureAuthority(string run, string sessionId);
    /// <summary>Reads brain inbox data for record recall.</summary>
    string? ReadRecordRecall(string runId);
    /// <summary>Reads brain inbox data for refresh stimuli.</summary>
    bool NeedsHoldChange(bool hold);
    /// <summary>Reads brain inbox data for refresh stimuli state.</summary>
    bool HasQueuedStimuli();
    /// <summary>Reads brain inbox data for reject brain event.</summary>
    string? ReadCurrentEvent();
    /// <summary>Reads brain inbox data for reject brain event event.</summary>
    string? ReadFailedEvent();
    /// <summary>Reads brain inbox data for request interest.</summary>
    bool IsRunningEvent(string origin, string? runId);
    /// <summary>Reads brain inbox data for resource pressure.</summary>
    long ReadResourcePressure();
    /// <summary>Reads brain inbox data for resource pressure count.</summary>
    long ReadResourcePressureCount();
    /// <summary>Reads brain inbox data for wake deferred.</summary>
    bool HasDueStimuli(string now);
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
    bool HasPriorCommand(string run, string digest);
    /// <summary>Reads brain origins data for budget progress.</summary>
    string? ReadBudgetProgress(string eventId, string? runId);
    /// <summary>Reads brain origins data for admit operating.</summary>
    string? ReadAdmitOperating(string root);
    /// <summary>Gets decision by run.</summary>
    string? GetDecisionByRun(string? runId);
    /// <summary>Reads brain origins data for reject brain event.</summary>
    bool HasDecisionCheckpoint(string id);
}

/// <summary>Persists brain changes in the command transaction.</summary>
public interface IBrainStore : IBrainReader
{
    /// <summary>Finish setup.</summary>
    void FinishSetup();
    /// <summary>Reserve setup.</summary>
    void ReserveSetup();
    /// <summary>Inserts brain config data for store brain.</summary>
    int Save(BrainConfig config);
    /// <summary>Revoke task permit.</summary>
    void RevokeTaskPermit(string brain, string workflow, string version);
    /// <summary>Permit task.</summary>
    void PermitTask(
        string brain,
        string workflow,
        string version,
        string? environment,
        string? revision,
        long? expires);
    /// <summary>Queue consolidation.</summary>
    void QueueConsolidation(string eventArg, string message, string created);
    /// <summary>Queue review.</summary>
    void QueueReview(
        string eventArg,
        string thread,
        string message,
        string created);
    /// <summary>Receive message.</summary>
    void ReceiveMessage(
        string eventArg,
        string thread,
        string message,
        bool remember,
        string created);
    /// <summary>Try activate.</summary>
    bool TryActivate(string run, string? brainEvent);
    /// <summary>Defer for allowance.</summary>
    bool DeferForAllowance(string runId, string wake);
    /// <summary>Mark capacity changed.</summary>
    void MarkCapacityChanged();
    /// <summary>Attach discovery.</summary>
    void AttachDiscovery(
        string run,
        string item,
        string? brainEvent,
        string now);
    /// <summary>Close experiment.</summary>
    void CloseExperiment(string reference, string? reply, string? reason);
    /// <summary>Commit disposition.</summary>
    void CommitDisposition(
        string state,
        string? reply,
        string? reason,
        string? wake,
        string eventId);
    /// <summary>Complete discovery.</summary>
    void CompleteDiscovery(string run, string state);
    /// <summary>Notify subscribers.</summary>
    int NotifySubscribers(string run, string now);
    /// <summary>Queue experiment.</summary>
    void QueueExperiment(string reference);
    /// <summary>Record recall.</summary>
    void RecordRecall(string runId, string sources);
    /// <summary>Refresh stimuli.</summary>
    int RefreshStimuli(bool hold);
    /// <summary>Reject event.</summary>
    bool RejectEvent(string state, string reason, string id);
    /// <summary>Cancel reviews.</summary>
    bool CancelReviews(string review, string reconsider);
    /// <summary>Retry review.</summary>
    bool RetryReview(string id, string reason, string wake);
    /// <summary>Save candidate.</summary>
    void SaveCandidate(string id, string reply);
    /// <summary>Settle decision.</summary>
    int SettleDecision(string eventId, string runId);
    /// <summary>Wake deferred.</summary>
    int WakeDeferred(string now);
    /// <summary>Link activation.</summary>
    void LinkActivation(string run, string? eventArg);
    /// <summary>Clear decision.</summary>
    void ClearDecision(string runId);
    /// <summary>Save decision.</summary>
    void SaveDecision(string eventId, string? runId, string decision);
}
