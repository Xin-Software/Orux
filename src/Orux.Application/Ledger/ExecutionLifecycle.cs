using System.Text.Json;
using Orux.Core;
using static Orux.Application.Ledger.LedgerRunLifecycle;

namespace Orux.Application.Ledger;

internal sealed class ExecutionLifecycle(
    LedgerSession writer,
    ActiveRunRegistry active,
    LedgerRunLifecycle runs,
    WorkflowCalls calls,
    LedgerSessions sessions)
{
    internal void CloseInteraction(string run, string state)
    {
        if (writer.Execution.BlockQuestions.UpdateCloseInteraction(run, state) > 0)
            writer.DescendantProjectionChanged(run);
    }

    internal void Change(string id, string state, string? result = null)
    {
        writer.Execution.Runs.UpdateChange(id, state, result, Now());
        AfterChange(id, state);
    }

    internal void AfterChange(string id, string state)
    {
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

    internal void SignalAfterCommit(string id) => writer.AfterCommit(() => active.Signal(id));

    private void CancelChildren(string id)
    {
        foreach ((string Id, string State) child in writer.Execution.Invocations.CancelChildren(id)
            .Select(r => (Id: r.Child, State: r.State)).ToList())
        {
            CloseInteraction(child.Id, "cancelled");
            Change(child.Id, Domain.Runs.Run.CancellationState(child.State));
            SignalAfterCommit(child.Id);
        }
    }
}
