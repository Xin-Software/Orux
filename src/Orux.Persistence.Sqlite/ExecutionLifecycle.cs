using Orux.Application;
using System.Text.Json;
using Orux.Core;
using static Orux.Persistence.Sqlite.SqliteRunLifecycle;

namespace Orux.Persistence.Sqlite;

internal sealed class ExecutionLifecycle(
    SqliteWriteContext writer,
    ActiveRunRegistry active,
    SqliteRunLifecycle runs,
    WorkflowCalls calls,
    SqliteSessions sessions)
{
    internal void CloseInteraction(string run, string state)
    {
        if (writer.Execution.BlockQuestions.UpdateCloseInteraction(run, state) > 0)
            writer.DescendantProjectionChanged(run);
    }

    internal void Change(string id, string state, string? result = null)
    {
        writer.Execution.Runs.UpdateChange(id, state, result, Now());
        if (state == "cancelling" || IsTerminal(state) && state != "completed")
        {
            CancelChildren(id);
        }
        if (IsTerminal(state))
            NotifyCaller(id, state);
        if (state is "resuming" or "cancelling" or "suspended")
            writer.AfterCommit(runs.Wake);
        Observability.Transitions.Add(1, new KeyValuePair<string, object?>("state", state));
        writer.ChildProjectionChanged(id);
        if (state == "suspended" || IsTerminal(state))
            calls.NotifySubscribers(id);
        if (state == "uncertain")
            writer.SessionQueueChanged(id);
    }

    private void NotifyCaller(string id, string state)
    {
        if (writer.Execution.Invocations.ReadNotifyCaller(id) is string parent)
        {
            string? parentState =
                writer.Execution.Runs.GetStateById(parent) as string;
            if (state is ("uncertain" or "interrupted") && parentState is ("failed" or "cancelled"))
                Change(parent, "uncertain");
            else if (parentState == "suspended")
                Change(parent, "resuming");
        }
    }

    internal (string State, JsonElement? Result) CompleteRun(Run run, JsonElement? result)
    {
        if (!calls.ValidOutput(run.RunId, result?.GetRawText()))
        {
            writer.Execution.RecordInvalidOutput(run.RunId);
            return ("failed", null);
        }
        if (writer.Queries.Get<RemainingAgeQuery, TimeSpan>(
            new RemainingAgeQuery(run)).Value <= TimeSpan.Zero)
        {
            string state = writer.Queries.Get<AmbiguousQuery, bool>(
                new AmbiguousQuery(run.RunId)).Value ? "uncertain" : "failed";
            writer.Execution.RecordTimeout(run.RunId);
            return (state, null);
        }
        if (writer.Execution.Runs.GetSessionById(run.RunId) is string)
            sessions.PublishContext(run.RunId);
        return ("completed", result);
    }

    private void CancelChildren(string id)
    {
        foreach ((string Id, string State) child in writer.Execution.Invocations.CancelChildren(id)
            .Select(r => (Id: r.Child, State: r.State)).ToList())
        {
            CloseInteraction(child.Id, "cancelled");
            Change(child.Id, child.State == "queued" ? "cancelled" : "cancelling");
            writer.AfterCommit(() => active.Signal(child.Id));
        }
    }
}

internal sealed record RunningRecoveriesQuery()
    : IQuery<List<Run>>;

internal sealed class RunningRecoveriesHandler(SqliteWriteContext writer)
    : QueryHandler<RunningRecoveriesQuery, List<Run>>
{
    /// <inheritdoc />
    protected override List<Run> Execute(RunningRecoveriesQuery message)
    {
        lock (writer.Sync)
            return writer.Execution.Runs.RunningRecoveries().Select(ReadRun).ToList();
    }
}

internal sealed record SuspendedQuery()
    : IQuery<List<Run>>;

internal sealed class SuspendedHandler(SqliteWriteContext writer)
    : QueryHandler<SuspendedQuery, List<Run>>
{
    /// <inheritdoc />
    protected override List<Run> Execute(SuspendedQuery message)
    {
        lock (writer.Sync)
            return writer.Execution.Runs.Suspended().Select(ReadRun).ToList();
    }
}

internal sealed record ObserveCommand(
    Run Run,
    string State,
    JsonElement? Result)
    : ICommand<int>;

internal sealed class ObserveHandler(
    SqliteWriteContext writer,
    Catalog catalog,
    SqliteToolOperations tools,
    WorkflowCalls calls,
    ExecutionLifecycle ledger)
    : CommandHandler<ObserveCommand, int>
{
    /// <inheritdoc />
    protected override int Execute(ObserveCommand message)
    {
        Run run = message.Run;
        string state = message.State;
        JsonElement? result = message.Result;
        if ((string?)writer.Execution.Runs.GetStateById(run.RunId) != run.State)
            return 0;
        if (state == "completed")
            (state, result) = ledger.CompleteRun(run, result);
        string? json = result is { } value
            ? JsonSerializer.Serialize(catalog.Secrets.Redact(value)) : null;
        ledger.Change(run.RunId, state, json);
        if (state is "uncertain" or "failed" or "interrupted")
            ledger.CloseInteraction(run.RunId, "invalidated");
        // Manual reconciliation has no dispatcher to release the checkout.
        if (run.State is "uncertain" or "interrupted")
            tools.ReleaseIfIdle(calls.TraceParent(run.RunId).Root);
        return 0;
    }
}

internal sealed record ResumeOperationCommand(string Run)
    : ICommand<int>;

internal sealed class ResumeOperationHandler(
    SqliteWriteContext writer,
    ExecutionLifecycle ledger)
    : CommandHandler<ResumeOperationCommand, int>
{
    /// <inheritdoc />
    protected override int Execute(ResumeOperationCommand message)
    {
        string run = message.Run;
        if (writer.Execution.Runs.GetStateById(run)
            is string state && state is "suspended" or "running")
            ledger.Change(
                run,
                "resuming");
        return 0;
    }
}
