using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Orux.Core;

namespace Orux.Workflows;

public sealed partial class Execution
{
    private async Task DispatchAsync(
        Run run,
        string prompt,
        InvocationOrigin origin,
        CancellationToken ct
    )
    {
        using IServiceScope scope = scopes.CreateScope();
        WorkflowState? previous = LoadState(run);
        if (run.State == "cancelling")
        {
            store.Observe(run, store.CancellationOutcome(run.RunId));
            return;
        }
        if (!store.PolicyCurrent(run) || previous == null && (
            run.State != "running" || calls.HasCalls(run.RunId) || store.HasAttempts(run.RunId)
            || store.LocalUncertain(run.RunId) || store.HasExternalIntent(run.RunId)))
        {
            store.Observe(run, "uncertain");
            return;
        }
        WorkflowState state = previous ?? new WorkflowState(run.WorkflowVersion);
        WorkflowDesign graph = catalog.DesignFor(run.WorkflowVersion)
            ?? throw new InvalidDataException("Missing pinned workflow.");
        while (!store.IsCancelling(run.RunId))
        {
            Bookmark? wait = null;
            if (state.Revision > 0)
            {
                if (!CanResume(run, state))
                {
                    store.Observe(run, "uncertain");
                    return;
                }
                string[] ordinary = OrdinaryVisits(run, state.Bookmarks).ToArray();
                string? visit = NextVisit(run, state, ordinary);
                if (visit == null)
                {
                    Wait(run, state, ordinary);
                    return;
                }
                wait = state.Bookmarks.Single(b => b.ActivityInstanceId == visit);
            }
            var turn = new WorkflowExecutionContext(
                run,
                state,
                graph,
                prompt,
                scope.ServiceProvider,
                ct
            );
            state.SubStatus = WorkflowSubStatus.Executing;
            Save(run, state);
            try
            {
                await turn.Execute(wait);
            }
            catch (Exception error) when (error is ApiError or InvalidOperationException or InvalidDataException
                && !store.Ambiguous(run.RunId))
            {
                state.SubStatus = WorkflowSubStatus.Faulted;
            }
            Save(run, state);
            if (state.SubStatus == WorkflowSubStatus.Suspended)
                foreach (string id in turn.Pending)
                    StartJob(run, graph, prompt, state, id);
            scope.ServiceProvider.GetRequiredService<IExecutionRecords>().CheckpointObserved(
                run.RunId
            );
            if (state.SubStatus == WorkflowSubStatus.Finished)
            {
                ObserveFinished(run, state);
                return;
            }
            if (state.SubStatus != WorkflowSubStatus.Suspended)
            {
                store.Observe(run, store.Ambiguous(run.RunId) ? "uncertain" : "failed");
                return;
            }
        }
    }

    private WorkflowState? LoadState(Run run) =>
        checkpoints.Read(run.RunId) is { } body
            ? JsonSerializer.Deserialize<WorkflowState>(body, WorkflowDesign.Json) : null;

    private void Save(Run run, WorkflowState state)
    {
        long expected = state.Revision++;
        checkpoints.Save(
            run.RunId,
            expected,
            JsonSerializer.Serialize(state, WorkflowDesign.Json)
        );
    }

    private string? NextVisit(Run run, WorkflowState state, string[] ordinary)
    {
        string? visit = state.Bookmarks.FirstOrDefault(b => HasReceipt(run, b))?.ActivityInstanceId
            ?? blocks.ResolvedVisit(run.RunId, ordinary);
        if (visit == null)
            visit = state.Bookmarks.FirstOrDefault(
            b => OperationReady(run, b) || ReceiptReady(run, b)
        )?.ActivityInstanceId;
        if (visit == null && SettlementReady(run, state.Bookmarks))
            visit = state.Bookmarks.First().ActivityInstanceId;
        return visit;
    }

    private void Wait(Run run, WorkflowState state, string[] ordinary)
    {
        if (state.Bookmarks.Any(
            b => SettlementBookmark(run, b) || OperationBookmark(run, b)
        ) && store.Ambiguous(run.RunId))
        {
            store.Observe(run, "uncertain");
            return;
        }
        blocks.WaitQuestions(run, ordinary, ordinary.Length == state.Bookmarks.Count);
        // A receipt may have committed between NextVisit and the suspension transaction.
        if (state.Bookmarks.Any(b => HasReceipt(run, b)))
            store.ResumeOperation(run.RunId);
    }

    private void ObserveOperation(Run run, object? terminal)
    {
        OperationalValue<JsonElement> operation =
            JsonSerializer.Deserialize<OperationalValue<JsonElement>>(
                terminal is JsonElement text ? text.GetString()! : (string)terminal!,
                WorkflowDesign.Json
            );
        string status = operation is OperationalCancelled ? "cancelled" : "failed";
        store.Observe(run, store.Ambiguous(run.RunId) ? "uncertain" : status);
    }

    private void ObserveFinished(Run run, WorkflowState state)
    {
        if (state.Output.TryGetValue("operation", out object? terminal))
        {
            ObserveOperation(run, terminal);
            return;
        }
        if (!state.Output.TryGetValue("result", out object? value))
        {
            store.Observe(run, store.Ambiguous(run.RunId) ? "uncertain" : "failed");
            return;
        }
        store.Observe(run, "completed", JsonSerializer.SerializeToElement(value));
    }
}
