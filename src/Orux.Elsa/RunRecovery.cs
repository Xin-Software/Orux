using System.Text.Json;
using Orux.Core;
using Microsoft.Extensions.DependencyInjection;
using Elsa.Workflows;
using Elsa.Workflows.Management;
using Elsa.Workflows.Management.Filters;
using Elsa.Workflows.Models;
using Elsa.Workflows.Runtime;
using Elsa.Workflows.Management.Entities;
using Elsa.Workflows.State;

namespace Orux.Workflows;

public sealed partial class Execution
{
    private async Task Reconcile(IServiceProvider services, CancellationToken stoppingToken)
    {
        await services.GetRequiredService<WorkflowLibrary>().Initialize();
        IWorkflowRuntime runtime =
            services.GetRequiredService<IWorkflowRuntime>();
        IWorkflowInstanceStore instances =
            services.GetRequiredService<IWorkflowInstanceStore>();
        foreach (Run run in store.Suspended())
        {
            WorkflowState? state = await LoadState(run, instances, runtime, stoppingToken);
            if (state == null || !await RecoverBackground(run, state, services, stoppingToken))
                RecoverWaiting(run, state);
            store.Release(run.RunId);
        }
        foreach (Run run in store.RunningRecoveries())
        {
            WorkflowState? state = await LoadState(run, instances, runtime, stoppingToken);
            if (state == null || !await RecoverBackground(run, state, services, stoppingToken)
                && !RecoverRunning(run, state))
                store.Observe(run, store.Ambiguous(run.RunId) ? "uncertain" : "interrupted");
            store.Release(run.RunId);
        }
    }

    private void RecoverWaiting(Run run, WorkflowState? state)
    {
        if (state == null || !CanResume(run, state))
            store.Observe(run, "uncertain");
        else if (ReadyToResume(run, state))
            store.Observe(run, "resuming");
    }

    private static async Task<WorkflowState?> LoadState(
        Run run,
        IWorkflowInstanceStore instances,
        IWorkflowRuntime runtime,
        CancellationToken stoppingToken
    )
    {
        WorkflowInstance? found = await instances.FindAsync(
            new WorkflowInstanceFilter { Id = run.RunId },
            stoppingToken
        );
        if (found == null)
            return null;
        IWorkflowClient client = await runtime.CreateClientAsync(run.RunId);
        return await client.ExportStateAsync(stoppingToken);
    }

    /// <summary>Checks independent terminal evidence without replaying a run.</summary>
    public async Task ReconcileTerminal(
        Run run,
        IWorkflowInstanceStore instances,
        IWorkflowRuntime runtime,
        CancellationToken cancellationToken
    )
    {
        if (store.Ambiguous(run.RunId) || !store.PolicyCurrent(run))
            throw new ApiError(409, "independent_evidence_required");
        WorkflowState state = await LoadState(run, instances, runtime, cancellationToken)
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

    private async Task<bool> RecoverBackground(
        Run run,
        WorkflowState state,
        IServiceProvider services,
        CancellationToken stoppingToken
    )
    {
        if (!state.Bookmarks.Any(b => BackgroundBookmark(run, b)))
            return false;
        if (state.DefinitionVersionId == run.WorkflowVersion && store.PolicyCurrent(
            run
        ) && MatchCalls(run, state.Bookmarks) &&
            await PendingBackgroundReceipts(run, state.Bookmarks, services, stoppingToken))
        {
            // Elsa owns completion delivery. Never replay the operation.
            if (run.State != "suspended")
                blocks.WaitQuestions(run, OrdinaryVisits(run, state.Bookmarks));
            await services
                .GetRequiredService<IBookmarkQueueSignaler>().TriggerAsync(stoppingToken);
        }
        else
            store.Observe(run, store.Ambiguous(run.RunId) ? "uncertain" : "interrupted");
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
            b => OperationReady(run, b) || ReceiptReady(run, b)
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
        if (state.Bookmarks.Count == 0 || store.Ambiguous(run.RunId)
            || !KnownBookmarks(run, state.Bookmarks))
            return false;
        if (ReadyToResume(run, state))
            store.Observe(run, "resuming");
        else
            Wait(run, state, OrdinaryVisits(run, state.Bookmarks).ToArray());
        return true;
    }

    private async Task<bool> PendingBackgroundReceipts(
        Run run,
        IEnumerable<Bookmark> bookmarks,
        IServiceProvider services,
        CancellationToken ct
    )
    {
        IBookmarkQueueStore queue = services.GetRequiredService<IBookmarkQueueStore>();
        foreach (Bookmark? bookmark in bookmarks.Where(b => BackgroundBookmark(run, b)))
            if (await queue.FindAsync(
                new Elsa.Workflows.Runtime.Filters.BookmarkQueueFilter
                { WorkflowInstanceId = run.RunId, BookmarkId = bookmark.Id },
                ct
            ) == null)
                return false;
        return true;
    }
}
