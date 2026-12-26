namespace Orux.Core.Storage;

internal abstract class BrainInboxMap
{
    internal sealed class IntegrationStimulusRow
    {
        internal string Message { get; init; } = null!;
        internal string Reply { get; init; } = null!;
    }

    internal sealed class ReceiptRow
    {
        internal string? Run { get; init; }
        internal string? Reply { get; init; }
        internal string? Reason { get; init; }
        internal string Event { get; init; } = null!;
        internal string Thread { get; init; } = null!;
        internal string Message { get; init; } = null!;
        internal string State { get; init; } = null!;
        internal string Sources { get; init; } = null!;
    }

    internal sealed class RecentWorkRow
    {
        internal string Event { get; init; } = null!;
        internal string Message { get; init; } = null!;
    }

    internal sealed class DiscoveryProgressRow
    {
        internal string Id { get; init; } = null!;
        internal long Revision { get; init; }
    }

    internal sealed class BrainStatusRow
    {
        internal string Thread { get; init; } = null!;
        internal string Message { get; init; } = null!;
    }

    internal abstract List<ReceiptRow> Activation(string run);
    internal abstract List<ReceiptRow> BrainHistory(string thread, string? eventId);
    internal abstract List<BrainStatusRow> BrainStatus();
    internal abstract List<DiscoveryProgressRow> DiscoveryProgress(string item);
    internal abstract object? GetAttemptsByEvent(string id);
    internal abstract object? GetRememberByEvent(string id);
    internal abstract object? GetThreadByEvent(string? brainEvent);
    internal abstract IEnumerable<IntegrationStimulusRow> IntegrationStimulus(
        string conversationId,
        int limit);
    internal abstract List<ReceiptRow> NextBrainActivation();
    internal abstract List<ReceiptRow> NextBrainActivationEvent();
    internal abstract long? ReadCanCompareEffort(string? runId, string eventId);
    internal abstract long? ReadCheckSource(string grant);
    internal abstract long? ReadCheckSourceThread(string conversationId, string text);
    internal abstract object? ReadCommandProfile(string run);
    internal abstract object? ReadEffortFor(string run);
    internal abstract object? ReadHeldWork();
    internal abstract object? ReadHeldWorkCount();
    internal abstract object? ReadImprovementEvidence(string reference);
    internal abstract long? ReadInstructionsFor(string run);
    internal abstract long? ReadLastWorking(string sessionId);
    internal abstract object? ReadProcedureAuthority(string run, string sessionId);
    internal abstract object? ReadRecordRecall(string runId);
    internal abstract long? ReadRefreshStimuli(bool hold);
    internal abstract long? ReadRefreshStimuliState();
    internal abstract object? ReadRejectBrainEvent();
    internal abstract object? ReadRejectBrainEventEvent();
    internal abstract long? ReadRequestInterest(string origin, string? runId);
    internal abstract object? ReadResourcePressure();
    internal abstract object? ReadResourcePressureCount();
    internal abstract long? ReadWakeDeferred(string now);
    internal abstract List<ReceiptRow> ReceiveBrainMessage(string eventId);
    internal abstract List<RecentWorkRow> RecentWork(string current, string profile);
    internal abstract List<ReceiptRow> RecordPromise(string eventArg);
    internal abstract int InsertConsolidate(string eventArg, string message, string created);
    internal abstract int InsertQueueReview(
        string eventArg,
        string thread,
        string message,
        string created);
    internal abstract int InsertReceiveBrainMessage(
        string eventArg,
        string thread,
        string message,
        bool remember,
        string created);
    internal abstract int UpdateAttachActivation(string run, string? brainEvent);
    internal abstract int UpdateAwaitAllowance(string runId, string wake);
    internal abstract int UpdateCapacityChanged();
    internal abstract int UpdateClaimDiscovery(
        string run,
        string item,
        string? brainEvent,
        string now);
    internal abstract int UpdateCloseExperiment(string reference, string? reply, string? reason);
    internal abstract int UpdateCommitDisposition(
        string state,
        string? reply,
        string? reason,
        string? wake,
        string eventId);
    internal abstract int UpdateCompleteDiscovery(string run, string state);
    internal abstract int UpdateNotifySubscribers(string run, string now);
    internal abstract int UpdateQueueExperiment(string reference);
    internal abstract int UpdateRecordRecall(string runId, string sources);
    internal abstract int UpdateRefreshStimuli(bool hold);
    internal abstract int UpdateRejectBrainEvent(string state, string reason, string id);
    internal abstract int UpdateReleasePromise(string review, string reconsider);
    internal abstract int UpdateRetryReview(string id, string reason, string wake);
    internal abstract int UpdateSaveCandidate(string id, string reply);
    internal abstract int UpdateSettleDecision(string eventId, string runId);
    internal abstract int UpdateWakeDeferred(string now);
}
