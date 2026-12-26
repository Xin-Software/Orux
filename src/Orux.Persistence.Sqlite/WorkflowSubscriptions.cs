using Orux.Application;
using Orux.Core;
using static Orux.Persistence.Sqlite.ConversationAttention;
using static Orux.Persistence.Sqlite.BrainInbox;
using static Orux.Persistence.Sqlite.SqliteRunLifecycle;

namespace Orux.Persistence.Sqlite;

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

internal sealed record SubscribeWorkflowCommand(
    string Run,
    string? Thread)
    : ICommand<object>;

internal sealed class SubscribeWorkflowHandler(
    SqliteWriteContext writer,
    WorkflowCalls ledger)
    : CommandHandler<SubscribeWorkflowCommand, object>
{
    /// <inheritdoc />
    protected override object Execute(SubscribeWorkflowCommand message)
    {
        string run = message.Run;
        string? thread = message.Thread;
        writer.Brain.RequireBrain();
        ledger.Runs.Get("local", run);
        if (writer.Execution.Invocations.ReadSubscribeWorkflow(run) == null)
            throw new ApiError(422, "not_delegated");
        if (thread != null)
            writer.Execution.WorkflowSubscriptions.InsertSubscribeWorkflow(run, thread);
        ledger.NotifySubscribers(run);
        return new { runId = run, conversationId = thread };
    }
}

internal sealed record WorkflowSubscriptionsQuery(string Thread)
    : IQuery<object>;

internal sealed class WorkflowSubscriptionsHandler(
    SqliteWriteContext writer)
    : QueryHandler<WorkflowSubscriptionsQuery, object>
{
    /// <inheritdoc />
    protected override object Execute(WorkflowSubscriptionsQuery message)
    {
        string thread = message.Thread;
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
}

internal sealed record OutstandingObligationsQuery(
    string? Thread,
    int Limit)
    : IQuery<object>;

internal sealed class OutstandingObligationsHandler(
    SqliteWriteContext writer)
    : QueryHandler<OutstandingObligationsQuery, object>
{
    /// <inheritdoc />
    protected override object Execute(OutstandingObligationsQuery message)
    {
        lock (writer.Sync)
            return writer.Promise.BrainPromises.OutstandingObligations(
                message.Thread,
                message.Limit)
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
}
