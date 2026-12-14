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
            if (state != null && await RecoverBackground(run, state, services, stoppingToken))
                continue;
            RecoverWaiting(run, state);
        }
        foreach (Run run in store.RunningRecoveries())
        {
            WorkflowState? state = await LoadState(run, instances, runtime, stoppingToken);
            if (state != null && await RecoverBackground(run, state, services, stoppingToken))
                continue;
            if (state != null && RecoverRunning(run, state))
                continue;
            store.Observe(run, store.Ambiguous(run.RunId) ? "uncertain" : "interrupted");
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
                blocks.WaitQuestions(
                    run,
                    state.Bookmarks.Where(
                    b => !BackgroundBookmark(run, b)
                        && !ReceiptBookmark(run, b)
                        && !SettlementBookmark(run, b)
                        && !OperationBookmark(run, b)
                ).Select(b => b.ActivityInstanceId!)
                );
            await services
                .GetRequiredService<IBookmarkQueueSignaler>().TriggerAsync(stoppingToken);
        }
        else store.Observe(run, store.Ambiguous(run.RunId) ? "uncertain" : "interrupted");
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
        if (!store.PolicyCurrent(run) || store.Ambiguous(run.RunId) || run.SessionId != null)
            return false;
        if (state.DefinitionVersionId == run.WorkflowVersion
            && state.SubStatus == WorkflowSubStatus.Finished
            && state.Output.TryGetValue("result", out object? output)
            && WireResult(run, output) is { } value)
        {
            store.Observe(run, "completed", value);
            return true;
        }
        return false;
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
            blocks.WaitQuestions(run, OrdinaryVisits(run, state.Bookmarks));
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
