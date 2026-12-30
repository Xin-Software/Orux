using static Orux.Application.Ledger.ConversationAttention;
using static Orux.Application.Ledger.BrainInbox;
using static Orux.Application.Ledger.LedgerRunLifecycle;

namespace Orux.Application.Ledger;

internal sealed partial class WorkflowCalls
{
    internal object OutstandingWork(string thread) => new
    {
        promises = new OutstandingObligationsReader(promiseData).Read(new(thread, 8)),
        delegated =
            executionData.OutstandingWork(thread)
                .Select(row => new { runId = row.Id, state = row.State }).ToList(),
    };

    internal sealed record Initiator(string EventId, string RunId);

    /// <inheritdoc />
    public Initiator? FindInitiator(string run) =>
        brainData.FindInitiator(run)
            .Select(row => new Initiator(row.Event, row.Run)).SingleOrDefault();

    private void SubscribeInitiator(string parent, string child)
    {
        if (FindInitiator(parent) is not { } source)
            return;
        if (!IsOperatorEvent(source.EventId))
            throw new InvalidOperationException("operator_request_required");
        Attention.CaptureSubject(WorkflowPrefix + child, source.RunId);
        executionData.SubscribeInitiator(child, source.EventId);
    }

    // Both local state changes and routing retries use authoritative run and interaction records.
    internal void NotifySubscribers(string run)
    {
        if (executionData.ReadNotifySubscribers(run) == null)
            return;
        int queued = brainData.NotifySubscribers(run, Now());
        if (queued > 0)
            commits.AfterCommit(Runs.Wake);
    }
}
