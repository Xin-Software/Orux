using System.Text.Json;
using Orux.Core;
using static Orux.Persistence.Sqlite.RunCommands;

namespace Orux.Persistence.Sqlite;

internal sealed class ExecutionLifecycle(
    SqliteWriteContext writer,
    ExecutionRecovery recovery,
    Catalog catalog,
    ActiveRunRegistry active,
    Action wake,
    Action<string> releaseCheckout,
    Action<string> notifySubscribers,
    Func<string, string?, bool> validOutput,
    Action<string> publishContext)
{
    /// <summary>Lists runs marked as running when recovery begins.</summary>
    internal List<Run> RunningRecoveries()
    {
        lock (writer.Sync)
            return writer.Execution.Runs.RunningRecoveries().Select(ReadRun).ToList();
    }

    /// <summary>Lists runs in the suspended state.</summary>
    internal List<Run> Suspended()
    {
        lock (writer.Sync)
            return writer.Execution.Runs.Suspended().Select(ReadRun).ToList();
    }

    /// <summary>Records a state observed by the dispatcher.</summary>
    internal void Observe(Run run, string state, JsonElement? result = null) => writer.Write(
        () =>
    {
        if ((string?)writer.Execution.Runs.GetStateById(run.RunId) != run.State)
            return 0;
        if (state == "completed")
            (state, result) = CompleteRun(run, result);
        string? json = result is { } value
            ? JsonSerializer.Serialize(catalog.Secrets.Redact(value)) : null;
        Change(run.RunId, state, json);
        if (state is "uncertain" or "failed" or "interrupted")
            CloseInteraction(run.RunId, "invalidated");
        // Manual reconciliation has no dispatcher to release the checkout.
        if (run.State is "uncertain" or "interrupted")
            releaseCheckout(run.RunId);
        return 0;
    });

    /// <summary>Marks a run for resumption after a native operation.</summary>
    internal void ResumeOperation(string run) => writer.Write(
        () =>
    {
        if (writer.Execution.Runs.GetStateById(run)
            is string state && state is "suspended" or "running")
            Change(
                run,
                "resuming");
        return 0;
    });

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
            writer.AfterCommit(wake);
        Observability.Transitions.Add(1, new KeyValuePair<string, object?>("state", state));
        writer.ChildProjectionChanged(id);
        if (state == "suspended" || IsTerminal(state))
            notifySubscribers(id);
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

    private (string State, JsonElement? Result) CompleteRun(Run run, JsonElement? result)
    {
        if (!validOutput(run.RunId, result?.GetRawText()))
        {
            writer.Execution.RecordInvalidOutput(run.RunId);
            return ("failed", null);
        }
        if (recovery.RemainingAge(run) <= TimeSpan.Zero)
        {
            string state = recovery.Ambiguous(run.RunId) ? "uncertain" : "failed";
            writer.Execution.RecordTimeout(run.RunId);
            return (state, null);
        }
        if (writer.Execution.Runs.GetSessionById(run.RunId) is string)
            publishContext(run.RunId);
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
