using System.Text.Json;
using Orux.Core;
using Microsoft.Extensions.DependencyInjection;

namespace Orux.Workflows;

public sealed partial class Execution
{
    private async Task Reconcile(IServiceProvider services, CancellationToken stoppingToken)
    {
        await services.GetRequiredService<WorkflowLibrary>().Initialize();
        foreach (Run run in store.Suspended())
        {
            WorkflowState? state = Restore(run);
            RecoverWaiting(run, state);
            store.Release(run.RunId);
        }
        foreach (Run run in store.RunningRecoveries())
        {
            WorkflowState? state = Restore(run);
            if (state?.SubStatus == WorkflowSubStatus.Executing)
                store.Observe(run, "uncertain");
            else if (state == null || !RecoverRunning(run, state))
                store.Observe(run, store.Ambiguous(run.RunId) ? "uncertain" : "interrupted");
            store.Release(run.RunId);
        }
    }

    private WorkflowState? Restore(Run run)
    {
        try
        {
            return LoadState(run);
        }
        catch (Exception error) when (error is JsonException or InvalidDataException)
        {
            return null;
        }
    }

    private void RecoverWaiting(Run run, WorkflowState? state)
    {
        if (state == null || !CanResume(run, state))
            store.Observe(run, "uncertain");
        else if (LostJob(run, state))
            store.Observe(run, store.Ambiguous(run.RunId) ? "uncertain" : "interrupted");
        else if (ReadyToResume(run, state))
            store.Observe(run, "resuming");
    }

    /// <summary>Checks independent terminal evidence without replaying a run.</summary>
    public void ReconcileTerminal(Run run)
    {
        if (store.Ambiguous(run.RunId) || !store.PolicyCurrent(run))
            throw new ApiError(409, "independent_evidence_required");
        WorkflowState state = LoadState(run)
            ?? throw new ApiError(409, "independent_evidence_required");
        if (state.DefinitionVersionId != run.WorkflowVersion)
            throw new ApiError(409, "version_mismatch");
        if (state.SubStatus == WorkflowSubStatus.Cancelled)
            store.Observe(run, "cancelled");
        else if (state.SubStatus == WorkflowSubStatus.Faulted)
            store.Observe(run, "failed");
        else if (!ObserveResult(run, state, manual: true))
            throw new ApiError(409, "independent_evidence_required");
    }

    private bool ObserveResult(Run run, WorkflowState state, bool manual)
    {
        if (state.SubStatus != WorkflowSubStatus.Finished
            || state.DefinitionVersionId != run.WorkflowVersion
            || state.Output.ContainsKey("operation")
            || !state.Output.TryGetValue("result", out object? output))
            return false;
        // A lost checkpoint cannot advance a session revision.
        if (run.SessionId != null)
        {
            if (manual)
                throw new ApiError(409, "session_recovery_required");
            return false;
        }
        store.Observe(run, "completed", JsonSerializer.SerializeToElement(output));
        return true;
    }

    private bool CanResume(Run run, WorkflowState state)
    {
        if (!MatchCalls(run, state.Bookmarks) || !store.PolicyCurrent(run))
            return false;
        return state.SubStatus == WorkflowSubStatus.Suspended
            && state.DefinitionVersionId == run.WorkflowVersion
            && state.Bookmarks.Count > 0 && KnownBookmarks(run, state.Bookmarks);
    }

    private bool ReadyToResume(Run run, WorkflowState state) =>
        SettlementReady(run, state.Bookmarks) || state.Bookmarks.Any(
            b => HasReceipt(run, b) || OperationReady(run, b) || ReceiptReady(run, b)
        );

    private bool RecoverRunning(Run run, WorkflowState state)
    {
        if (!MatchCalls(run, state.Bookmarks))
        {
            store.Observe(run, "uncertain");
            return true;
        }
        if (RecoverSuspended(run, state))
            return true;
        if (store.PolicyCurrent(run) && state.DefinitionVersionId == run.WorkflowVersion
            && state.SubStatus == WorkflowSubStatus.Finished
            && state.Output.TryGetValue("operation", out object? terminal))
        {
            ObserveOperation(run, terminal);
            return true;
        }
        return store.PolicyCurrent(run) && !store.Ambiguous(run.RunId)
            && ObserveResult(run, state, manual: false);
    }

    private bool RecoverSuspended(Run run, WorkflowState state)
    {
        if (!store.PolicyCurrent(run) || state.DefinitionVersionId != run.WorkflowVersion
            || state.SubStatus != WorkflowSubStatus.Suspended)
            return false;
        if (state.Bookmarks.Count == 0 || LostJob(run, state) || store.Ambiguous(run.RunId)
            || !KnownBookmarks(run, state.Bookmarks))
            return false;
        if (ReadyToResume(run, state))
            store.Observe(run, "resuming");
        else
            Wait(run, state, OrdinaryVisits(run, state.Bookmarks).ToArray());
        return true;
    }
}
