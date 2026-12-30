using System.Text.Json;
using static Orux.Application.RunManagement.RunDispatch;

namespace Orux.Application.RunManagement;

internal sealed class ExecutionLifecycle(
    ICommitActions commits,
    IExecutionChanges executionChanges,
    IExecutionStore executionData,
    IQueryBus queries,
    ActiveRunRegistry active,
    RunSignals runSignals,
    WorkflowSubscriptions workflowSubscriptions,
    WorkflowValidation workflowValidation,
    SessionContexts sessionContexts)
{
    internal void CloseInteraction(string run, string state)
    {
        if (executionData.CloseInteraction(run, state))
            executionChanges.DescendantProjectionChanged(run);
    }

    internal void Change(string id, string state, string? result = null)
    {
        executionData.ChangeState(id, state, result, Now());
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
            commits.AfterCommit(runSignals.Wake);
        commits.AfterCommit(() =>
            Observability.Transitions.Add(1, new KeyValuePair<string, object?>("state", state)));
        executionChanges.ChildProjectionChanged(id);
        if (state == "suspended" || IsTerminal(state))
            workflowSubscriptions.NotifySubscribers(id);
        if (state == "uncertain")
            executionChanges.SessionQueueChanged(id);
    }

    private void NotifyCaller(string id, string state)
    {
        if (executionData.ReadNotifyCaller(id) is string parent)
        {
            string? parentState =
                executionData.GetStateById(parent);
            if (state is ("uncertain" or "interrupted") && parentState is ("failed" or "cancelled"))
                Change(parent, "uncertain");
            else if (parentState == "suspended")
                Change(parent, "resuming");
        }
    }

    internal (string State, JsonElement? Result) CompleteRun(Run run, JsonElement? result)
    {
        if (!workflowValidation.ValidOutput(run.RunId, result?.GetRawText()))
        {
            executionData.RecordInvalidOutput(run.RunId);
            return ("failed", null);
        }
        if (queries.Get<RemainingAgeQuery, TimeSpan>(
            new RemainingAgeQuery(run)).Require() <= TimeSpan.Zero)
        {
            string state = queries.Get<AmbiguousQuery, bool>(
                new AmbiguousQuery(run.RunId)).Require() ? "uncertain" : "failed";
            executionData.RecordTimeout(run.RunId);
            return (state, null);
        }
        if (executionData.GetSessionById(run.RunId) is string)
            sessionContexts.PublishContext(run.RunId);
        return ("completed", result);
    }

    internal void SignalAfterCommit(string id) => commits.AfterCommit(() => active.Signal(id));

    private void CancelChildren(string id)
    {
        foreach ((string Id, string State) child in executionData.CancelChildren(id)
            .Select(r => (Id: r.Child, State: r.State)).ToList())
        {
            CloseInteraction(child.Id, "cancelled");
            Change(child.Id, Domain.Runs.Run.CancellationState(child.State));
            SignalAfterCommit(child.Id);
        }
    }
}
