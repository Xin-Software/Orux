using Orux.Core;
using static Orux.Persistence.Sqlite.AttentionCommands;
using static Orux.Persistence.Sqlite.BrainInbox;
using static Orux.Persistence.Sqlite.RunCommands;

namespace Orux.Persistence.Sqlite;

internal sealed partial class WorkflowCalls
{
    internal object SubscribeWorkflow(string run, string? thread)
    {
        return writer.Write(
            () =>
            {
                writer.Brain.RequireBrain();
                Runs.Get("local", run);
                if (writer.Execution.Invocations.ReadSubscribeWorkflow(run) == null)
                    throw new ApiError(422, "not_delegated");
                if (thread != null)
                    writer.Execution.WorkflowSubscriptions.InsertSubscribeWorkflow(run, thread);
                NotifySubscribers(run);
                return new { runId = run, conversationId = thread };
            });
    }

    internal object WorkflowSubscriptions(string thread)
    {
        lock (writer.Sync)
            return writer.Execution.WorkflowSubscriptions.WorkflowSubscriptions(thread)
                .Select(r => new
                {
                    runId = r.Id,
                    state = r.State,
                    parent = r.Parent,
                    sessionId = r.Session,
                    version = r.Version
                }).ToList();
    }

    internal object OutstandingObligations(string? thread = null, int limit = 32)
    {
        lock (writer.Sync)
            return writer.Promise.BrainPromises.OutstandingObligations(thread, limit)
                .Select(row => new
                {
                    id = row.Id,
                    objective = row.Objective,
                    reviewAt = row.ReviewAt,
                    kind = row.Kind,
                    conversationId = row.Thread,
                    sourceEventId = row.Event,
                    contextId = row.Focus,
                }).ToList();
    }

    internal object OutstandingWork(string thread) => new
    {
        promises = OutstandingObligations(thread, 8),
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
