using Orux.Application.Resources.Queries;
using Orux.Application.ToolExecution.Queries;
using Orux.Application.Runs.Commands;
using Orux.Application.Runs.Queries;
using Xin.Libs.Framework;
using Orux.Application.Ports;
using Orux.Application.Workflows;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;

namespace Orux.Workflows;

public sealed partial class Execution
{
    private async Task DispatchAsync(
        Run run,
        string prompt,
        CancellationToken ct)
    {
        using IServiceScope scope = scopes.CreateScope();
        WorkflowState? previous = LoadState(run);
        if (run.State == "cancelling")
        {
            ObserveCancellation(run, previous);
            return;
        }
        if (!queries.PolicyCurrent(run) || previous == null && UnsafeToStart(run))
        {
            commands.Observe(run, "uncertain");
            return;
        }
        WorkflowState state = previous ?? new WorkflowState(run.WorkflowVersion);
        WorkflowDesign graph = catalog.DesignFor(run.WorkflowVersion)
            ?? throw new InvalidDataException("Missing pinned workflow.");
        while (!queries.IsCancelling(run.RunId))
        {
            Bookmark? wait = state.Revision == 0 ? null : ResumeTarget(run, state);
            if (wait == null && state.Revision > 0)
                return;
            await ExecuteTurn(run, state, graph, prompt, scope.ServiceProvider, wait, ct);
            if (state.SubStatus == WorkflowSubStatus.Suspended)
                continue;
            ObserveTerminal(run, state);
            return;
        }
    }

    private void ObserveCancellation(Run run, WorkflowState? state)
    {
        string outcome = queries.CancellationOutcome(run.RunId);
        if (state != null && outcome is "cancelled" or "failed")
        {
            state.SubStatus = outcome == "cancelled"
                ? WorkflowSubStatus.Cancelled : WorkflowSubStatus.Faulted;
            Save(run, state);
        }
        commands.Observe(run, outcome);
    }

    private void ObserveTerminal(Run run, WorkflowState state)
    {
        if (state.SubStatus == WorkflowSubStatus.Finished)
            ObserveFinished(run, state);
        else
            commands.Observe(run, queries.Ambiguous(run.RunId) ? "uncertain" : "failed");
    }

    private bool UnsafeToStart(Run run)
    {
        if (run.State != "running" || calls.HasCalls(run.RunId) || queries.HasAttempts(run.RunId))
            return true;
        return queries.LocalUncertain(run.RunId) || queries.HasExternalIntent(run.RunId);
    }

    private Bookmark? ResumeTarget(Run run, WorkflowState state)
    {
        if (!CanResume(run, state))
        {
            commands.Observe(run, "uncertain");
            return null;
        }
        string[] ordinary = OrdinaryVisits(run, state.Bookmarks).ToArray();
        string? visit = NextVisit(run, state, ordinary);
        if (visit != null)
            return state.Bookmarks.Single(b => b.ActivityInstanceId == visit);
        Wait(run, state, ordinary);
        return null;
    }

    private async Task ExecuteTurn(
        Run run,
        WorkflowState state,
        WorkflowDesign graph,
        string prompt,
        IServiceProvider services,
        Bookmark? wait,
        CancellationToken ct)
    {
        var turn = new WorkflowExecutionContext(
            run,
            state,
            graph,
            prompt,
            services,
            ct);
        state.SubStatus = WorkflowSubStatus.Executing;
        Save(run, state);
        try
        {
            await turn.Execute(wait);
        }
        catch (Exception error) when (
            error is ApiError or InvalidOperationException or InvalidDataException
                or WriteRolledBackException
            && !queries.Ambiguous(run.RunId))
        {
            state.SubStatus = WorkflowSubStatus.Faulted;
        }
        Save(run, state, observed: true);
        if (state.SubStatus == WorkflowSubStatus.Suspended)
            foreach (string id in turn.Pending)
                StartJob(run, graph, prompt, state, id);
    }

    private WorkflowState? LoadState(Run run) =>
        checkpoints.Read(run.RunId) is { } body
            ? JsonSerializer.Deserialize<WorkflowState>(body, WorkflowDesign.Json) : null;

    private void Save(Run run, WorkflowState state, bool observed = false)
    {
        long expected = state.Revision++;
        checkpoints.Save(
            run.RunId,
            expected,
            JsonSerializer.Serialize(state.Checkpoint(), WorkflowDesign.Json),
            observed);
    }

    private string? NextVisit(Run run, WorkflowState state, string[] ordinary)
    {
        string? visit = state.Bookmarks.FirstOrDefault(b => HasReceipt(run, b))?.ActivityInstanceId
            ?? blocks.ResolvedVisit(run.RunId, ordinary);
        if (visit == null)
            visit = state.Bookmarks.FirstOrDefault(
            b => OperationReady(run, b) || ReceiptReady(run, b))?.ActivityInstanceId;
        if (visit == null && SettlementReady(run, state.Bookmarks))
            visit = state.Bookmarks.First().ActivityInstanceId;
        return visit;
    }

    private void Wait(Run run, WorkflowState state, string[] ordinary)
    {
        if (state.Bookmarks.Any(
            b => SettlementBookmark(run, b) || OperationBookmark(run, b))
                && queries.Ambiguous(run.RunId))
        {
            commands.Observe(run, "uncertain");
            return;
        }
        blocks.WaitQuestions(run, ordinary, ordinary.Length == state.Bookmarks.Count);
        // A receipt may have committed between NextVisit and the suspension transaction.
        if (state.Bookmarks.Any(b => HasReceipt(run, b)))
            commands.ResumeOperation(run.RunId);
    }

    private void ObserveOperation(Run run, object? terminal)
    {
        OperationalValue<JsonElement> operation =
            JsonSerializer.Deserialize<OperationalValue<JsonElement>>(
                terminal is JsonElement text ? text.GetString()! : (string)terminal!,
                WorkflowDesign.Json);
        string status = operation is OperationalCancelled ? "cancelled" : "failed";
        commands.Observe(run, queries.Ambiguous(run.RunId) ? "uncertain" : status);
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
            commands.Observe(run, queries.Ambiguous(run.RunId) ? "uncertain" : "failed");
            return;
        }
        commands.Observe(run, "completed", JsonSerializer.SerializeToElement(value));
    }
}
