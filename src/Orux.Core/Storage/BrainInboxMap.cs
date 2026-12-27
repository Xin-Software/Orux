namespace Orux.Core.Storage;

/// <summary>Defines storage operations for brain inbox.</summary>
public abstract class BrainInboxMap
{
    /// <summary>Projects integration stimulus data from brain inbox.</summary>
    public sealed class IntegrationStimulusRow
    {
        /// <summary>Gets the message.</summary>
        public string Message { get; init; } = null!;
        /// <summary>Gets the reply.</summary>
        public string Reply { get; init; } = null!;
    }

    /// <summary>Projects receipt data from brain inbox.</summary>
    public sealed class ReceiptRow
    {
        /// <summary>Gets the run.</summary>
        public string? Run { get; init; }
        /// <summary>Gets the reply.</summary>
        public string? Reply { get; init; }
        /// <summary>Gets the reason.</summary>
        public string? Reason { get; init; }
        /// <summary>Gets the event.</summary>
        public string Event { get; init; } = null!;
        /// <summary>Gets the thread.</summary>
        public string Thread { get; init; } = null!;
        /// <summary>Gets the message.</summary>
        public string Message { get; init; } = null!;
        /// <summary>Gets the state.</summary>
        public string State { get; init; } = null!;
        /// <summary>Gets the sources.</summary>
        public string Sources { get; init; } = null!;
    }

    /// <summary>Projects recent work data from brain inbox.</summary>
    public sealed class RecentWorkRow
    {
        /// <summary>Gets the event.</summary>
        public string Event { get; init; } = null!;
        /// <summary>Gets the message.</summary>
        public string Message { get; init; } = null!;
    }

    /// <summary>Projects discovery progress data from brain inbox.</summary>
    public sealed class DiscoveryProgressRow
    {
        /// <summary>Gets the record identifier.</summary>
        public string Id { get; init; } = null!;
        /// <summary>Gets the revision.</summary>
        public long Revision { get; init; }
    }

    /// <summary>Projects brain status data from brain inbox.</summary>
    public sealed class BrainStatusRow
    {
        /// <summary>Gets the thread.</summary>
        public string Thread { get; init; } = null!;
        /// <summary>Gets the message.</summary>
        public string Message { get; init; } = null!;
    }

    /// <summary>Returns activation for brain inbox.</summary>
    public abstract List<ReceiptRow> Activation(string run);
    /// <summary>Returns brain history for brain inbox.</summary>
    public abstract List<ReceiptRow> BrainHistory(string thread, string? eventId);
    /// <summary>Returns brain status for brain inbox.</summary>
    public abstract List<BrainStatusRow> BrainStatus();
    /// <summary>Returns discovery progress for brain inbox.</summary>
    public abstract List<DiscoveryProgressRow> DiscoveryProgress(string item);
    /// <summary>Gets attempts by event.</summary>
    public abstract object? GetAttemptsByEvent(string id);
    /// <summary>Gets remember by event.</summary>
    public abstract object? GetRememberByEvent(string id);
    /// <summary>Gets thread by event.</summary>
    public abstract object? GetThreadByEvent(string? brainEvent);
    /// <summary>Returns integration stimulus for brain inbox.</summary>
    public abstract IEnumerable<IntegrationStimulusRow> IntegrationStimulus(
        string conversationId,
        int limit);
    /// <summary>Returns next brain activation for brain inbox.</summary>
    public abstract List<ReceiptRow> NextBrainActivation();
    /// <summary>Returns next brain activation event for brain inbox.</summary>
    public abstract List<ReceiptRow> NextBrainActivationEvent();
    /// <summary>Reads brain inbox data for can compare effort.</summary>
    public abstract long? ReadCanCompareEffort(string? runId, string eventId);
    /// <summary>Reads brain inbox data for check source.</summary>
    public abstract long? ReadCheckSource(string grant);
    /// <summary>Reads brain inbox data for check source thread.</summary>
    public abstract long? ReadCheckSourceThread(string conversationId, string text);
    /// <summary>Reads brain inbox data for command profile.</summary>
    public abstract object? ReadCommandProfile(string run);
    /// <summary>Reads brain inbox data for effort for.</summary>
    public abstract object? ReadEffortFor(string run);
    /// <summary>Reads brain inbox data for held work.</summary>
    public abstract object? ReadHeldWork();
    /// <summary>Reads brain inbox data for held work count.</summary>
    public abstract object? ReadHeldWorkCount();
    /// <summary>Reads brain inbox data for improvement evidence.</summary>
    public abstract object? ReadImprovementEvidence(string reference);
    /// <summary>Reads brain inbox data for instructions for.</summary>
    public abstract long? ReadInstructionsFor(string run);
    /// <summary>Reads brain inbox data for last working.</summary>
    public abstract long? ReadLastWorking(string sessionId);
    /// <summary>Reads brain inbox data for procedure authority.</summary>
    public abstract object? ReadProcedureAuthority(string run, string sessionId);
    /// <summary>Reads brain inbox data for record recall.</summary>
    public abstract object? ReadRecordRecall(string runId);
    /// <summary>Reads brain inbox data for refresh stimuli.</summary>
    public abstract long? ReadRefreshStimuli(bool hold);
    /// <summary>Reads brain inbox data for refresh stimuli state.</summary>
    public abstract long? ReadRefreshStimuliState();
    /// <summary>Reads brain inbox data for reject brain event.</summary>
    public abstract object? ReadRejectBrainEvent();
    /// <summary>Reads brain inbox data for reject brain event event.</summary>
    public abstract object? ReadRejectBrainEventEvent();
    /// <summary>Reads brain inbox data for request interest.</summary>
    public abstract long? ReadRequestInterest(string origin, string? runId);
    /// <summary>Reads brain inbox data for resource pressure.</summary>
    public abstract object? ReadResourcePressure();
    /// <summary>Reads brain inbox data for resource pressure count.</summary>
    public abstract object? ReadResourcePressureCount();
    /// <summary>Reads brain inbox data for wake deferred.</summary>
    public abstract long? ReadWakeDeferred(string now);
    /// <summary>Returns receive brain message for brain inbox.</summary>
    public abstract List<ReceiptRow> ReceiveBrainMessage(string eventId);
    /// <summary>Returns recent work for brain inbox.</summary>
    public abstract List<RecentWorkRow> RecentWork(string current, string profile);
    /// <summary>Records promise.</summary>
    public abstract List<ReceiptRow> RecordPromise(string eventArg);
    /// <summary>Inserts brain inbox data for consolidate.</summary>
    public abstract int InsertConsolidate(string eventArg, string message, string created);
    /// <summary>Inserts brain inbox data for queue review.</summary>
    public abstract int InsertQueueReview(
        string eventArg,
        string thread,
        string message,
        string created);
    /// <summary>Inserts brain inbox data for receive brain message.</summary>
    public abstract int InsertReceiveBrainMessage(
        string eventArg,
        string thread,
        string message,
        bool remember,
        string created);
    /// <summary>Updates brain inbox data for attach activation.</summary>
    public abstract int UpdateAttachActivation(string run, string? brainEvent);
    /// <summary>Updates brain inbox data for await allowance.</summary>
    public abstract int UpdateAwaitAllowance(string runId, string wake);
    /// <summary>Updates brain inbox data for capacity changed.</summary>
    public abstract int UpdateCapacityChanged();
    /// <summary>Updates brain inbox data for claim discovery.</summary>
    public abstract int UpdateClaimDiscovery(
        string run,
        string item,
        string? brainEvent,
        string now);
    /// <summary>Updates brain inbox data for close experiment.</summary>
    public abstract int UpdateCloseExperiment(string reference, string? reply, string? reason);
    /// <summary>Updates brain inbox data for commit disposition.</summary>
    public abstract int UpdateCommitDisposition(
        string state,
        string? reply,
        string? reason,
        string? wake,
        string eventId);
    /// <summary>Updates brain inbox data for complete discovery.</summary>
    public abstract int UpdateCompleteDiscovery(string run, string state);
    /// <summary>Updates brain inbox data for notify subscribers.</summary>
    public abstract int UpdateNotifySubscribers(string run, string now);
    /// <summary>Updates brain inbox data for queue experiment.</summary>
    public abstract int UpdateQueueExperiment(string reference);
    /// <summary>Updates brain inbox data for record recall.</summary>
    public abstract int UpdateRecordRecall(string runId, string sources);
    /// <summary>Updates brain inbox data for refresh stimuli.</summary>
    public abstract int UpdateRefreshStimuli(bool hold);
    /// <summary>Updates brain inbox data for reject brain event.</summary>
    public abstract int UpdateRejectBrainEvent(string state, string reason, string id);
    /// <summary>Updates brain inbox data for release promise.</summary>
    public abstract int UpdateReleasePromise(string review, string reconsider);
    /// <summary>Updates brain inbox data for retry review.</summary>
    public abstract int UpdateRetryReview(string id, string reason, string wake);
    /// <summary>Updates brain inbox data for save candidate.</summary>
    public abstract int UpdateSaveCandidate(string id, string reply);
    /// <summary>Updates brain inbox data for settle decision.</summary>
    public abstract int UpdateSettleDecision(string eventId, string runId);
    /// <summary>Updates brain inbox data for wake deferred.</summary>
    public abstract int UpdateWakeDeferred(string now);
}
