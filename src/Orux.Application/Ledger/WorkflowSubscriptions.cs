using static Orux.Application.Ledger.ConversationAttention;
using static Orux.Application.Ledger.BrainInbox;
using static Orux.Application.Ledger.LedgerRunLifecycle;

namespace Orux.Application.Ledger;

internal sealed partial class WorkflowCalls
{
    internal object OutstandingWork(string thread) => new
    {
        promises = writer.Queries.Get<OutstandingObligationsQuery, object>(
            new OutstandingObligationsQuery(thread, 8)).Value,
        delegated =
            writer.Execution.WorkflowSubscriptions.OutstandingWork(thread)
                .Select(row => new { runId = row.Id, state = row.State }).ToList(),
    };

    internal sealed record Initiator(string EventId, string RunId);

    internal Initiator? FindInitiator(string run) =>
        writer.Brain.BrainOrigins.FindInitiator(run)
            .Select(row => new Initiator(row.Event, row.Run)).SingleOrDefault();

    private void SubscribeInitiator(string parent, string child)
    {
        if (FindInitiator(parent) is not { } source)
            return;
        if (!IsOperatorEvent(source.EventId))
            throw new InvalidOperationException("operator_request_required");
        Attention.CaptureSubject(WorkflowPrefix + child, source.RunId);
        writer.Execution.WorkflowSubscriptions.InsertSubscribeInitiator(child, source.EventId);
    }

    // Both local state changes and routing retries use authoritative run and interaction records.
    internal void NotifySubscribers(string run)
    {
        if (writer.Execution.WorkflowSubscriptions.ReadNotifySubscribers(run) == null)
            return;
        int queued = writer.Brain.BrainInbox.UpdateNotifySubscribers(run, Now());
        if (queued > 0)
            writer.AfterCommit(Runs.Wake);
    }
}
