using System.Text.Json;
using static Orux.Application.Runs.RunFacts;

namespace Orux.Application.Runs;

internal sealed class ExecutionLifecycle(
    IRunStore runs,
    ICommitActions commits,
    IExecutionChanges executionChanges,
    IInteractionStore questions,
    IInvocationReader invocationData,
    IRunMetadataStore metadata,
    RunAgeReader age,
    AmbiguityReader ambiguity,
    ActiveRunRegistry active,
    RunSignals runSignals,
    WorkflowSubscriptions workflowSubscriptions,
    WorkflowValidation workflowValidation,
    SessionContexts sessionContexts)
{
    internal void CloseInteraction(string run, string state)
    {
        if (questions.CloseInteraction(run, state))
            executionChanges.DescendantProjectionChanged(run);
    }

    internal void Expire(string id)
    {
        // Expiring an earlier parent in this batch may already have cancelled this child.
        Domain.Runs.Run run = runs.LoadForUpdate(id);
        if (!run.Expire())
            return;
        metadata.RecordTimeout(id);
        CloseInteraction(id, "expired");
        runs.Save(run);
        AfterChange(id, run.State);
        SignalAfterCommit(id);
    }

    internal void Change(string id, string state, string? result = null)
    {
        Domain.Runs.Run run = runs.LoadForUpdate(id);
        run.Observe(state, result);
        if (run.State == run.OriginalState)
            return;
        runs.Save(run);
        AfterChange(id, run.State);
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
        if (invocationData.FindCaller(id) is string parent)
        {
            string? parentState =
                metadata.GetStateById(parent);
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
            metadata.RecordInvalidOutput(run.RunId);
            return ("failed", null);
        }
        if (age.Remaining(run) <= TimeSpan.Zero)
        {
            string state = ambiguity.Ambiguous(run.RunId) ? "uncertain" : "failed";
            metadata.RecordTimeout(run.RunId);
            return (state, null);
        }
        if (metadata.GetSessionById(run.RunId) is string)
            sessionContexts.PublishContext(run.RunId);
        return ("completed", result);
    }

    internal void SignalAfterCommit(string id) => commits.AfterCommit(() => active.Signal(id));

    private void CancelChildren(string id)
    {
        foreach ((string Id, string State) child in invocationData.CancelChildren(id)
            .Select(r => (Id: r.Child, State: r.State)).ToList())
        {
            CloseInteraction(child.Id, "cancelled");
            Change(child.Id, Domain.Runs.Run.CancellationState(child.State));
            SignalAfterCommit(child.Id);
        }
    }
}
