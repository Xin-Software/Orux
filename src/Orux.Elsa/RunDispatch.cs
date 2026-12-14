using System.Text.Json;
using Elsa.Workflows;
using Elsa.Workflows.Management;
using Elsa.Workflows.Management.Entities;
using Elsa.Workflows.Management.Filters;
using Elsa.Workflows.Models;
using Elsa.Workflows.Runtime;
using Elsa.Workflows.Runtime.Messages;
using Elsa.Workflows.State;
using Microsoft.Extensions.DependencyInjection;
using Orux.Core;

namespace Orux.Workflows;

public sealed partial class Execution
{
    private static string WireResult(
        Run run,
        object? output
    ) => System.Text.Json.JsonSerializer.Serialize(output);

    private async Task DispatchAsync(
        Run run,
        string prompt,
        InvocationOrigin origin,
        CancellationToken ct
    )
    {
        using IServiceScope scope = scopes.CreateScope();
        IWorkflowRuntime runtime = scope.ServiceProvider.GetRequiredService<IWorkflowRuntime>();
        IWorkflowInstanceStore instances =
            scope.ServiceProvider.GetRequiredService<IWorkflowInstanceStore>();
        IWorkflowClient client = await runtime.CreateClientAsync(run.RunId);
        WorkflowInstance? instance = await instances.FindAsync(
            new WorkflowInstanceFilter { Id = run.RunId },
            ct
        );
        if (run.State != "cancelling" && !store.PolicyCurrent(run))
        {
            store.Observe(run, "uncertain");
            return;
        }
        var input = new Dictionary<string, object> { ["prompt"] = prompt };
        if (instance == null && !await Start(run, origin, input, scope, client, ct))
            return;
        WorkflowState state = await client.ExportStateAsync(ct);
        if (state.DefinitionVersionId != run.WorkflowVersion || !MatchCalls(run, state.Bookmarks))
        {
            store.Observe(run, "uncertain");
            return;
        }
        state = await Advance(run, client, state, input, ct);
        if (run.State != "cancelling")
        {
            WorkflowState? resumed = await Resume(run, state, client, input, ct);
            if (resumed == null)
                return;
            state = resumed;
            if (state.SubStatus == WorkflowSubStatus.Finished)
            {
                ObserveFinished(run, state);
                return;
            }
        }
        ObserveState(run, state);
    }

    private async Task<WorkflowState> Advance(
        Run run,
        IWorkflowClient client,
        WorkflowState state,
        Dictionary<string, object> input,
        CancellationToken ct
    )
    {
        if (run.State == "cancelling" && state.SubStatus is not (WorkflowSubStatus.Finished
                or WorkflowSubStatus.Cancelled or WorkflowSubStatus.Faulted))
        {
            await client.CancelAsync(ct);
            state = await client.ExportStateAsync(ct);
        }
        if (state.SubStatus == WorkflowSubStatus.Pending
            && run.State == "running"
            && Unattempted(run))
        {
            await client.RunInstanceIfPendingAsync(
                new RunWorkflowInstanceRequest { Input = input },
                ct
            );
            state = await client.ExportStateAsync(ct);
        }
        return state;
    }

    private bool Unattempted(Run run) =>
        !calls.HasCalls(run.RunId) && !store.HasAttempts(run.RunId) && !store.Ambiguous(run.RunId);

    private async Task<bool> Start(
        Run run,
        InvocationOrigin origin,
        Dictionary<string, object> input,
        IServiceScope scope,
        IWorkflowClient client,
        CancellationToken ct
    )
    {
        if (run.State == "cancelling")
        {
            store.Observe(run, store.CancellationOutcome(run.RunId));
            return false;
        }
        if (run.State != "running" || calls.HasCalls(run.RunId) || store.HasAttempts(run.RunId))
        {
            store.Observe(run, "uncertain");
            return false;
        }
        if (store.LocalUncertain(run.RunId) || store.HasExternalIntent(run.RunId))
        {
            store.Observe(run, "uncertain");
            return false;
        }
        await scope.ServiceProvider.GetRequiredService<WorkflowLibrary>().EnsureImported(
            run.WorkflowVersion,
            ct
        );
        await client.CreateAndRunInstanceAsync(
            new CreateAndRunWorkflowInstanceRequest
            {
                WorkflowDefinitionHandle = WorkflowDefinitionHandle.ByDefinitionVersionId(
                run.WorkflowVersion
            ),
                ParentId = origin.Parent,
                SchedulingWorkflowInstanceId = origin.Parent,
                SchedulingActivityExecutionId = origin.Visit,
                SchedulingCallStackDepth = origin.Depth,
                Input = input,
            },
            ct
        );
        return true;
    }

    private async Task<WorkflowState?> Resume(
        Run run,
        WorkflowState state,
        IWorkflowClient client,
        Dictionary<string, object> input,
        CancellationToken ct
    )
    {
        while (state.SubStatus == WorkflowSubStatus.Suspended && !store.IsCancelling(run.RunId))
        {
            if (!MatchCalls(run, state.Bookmarks) || !KnownBookmarks(run, state.Bookmarks))
            {
                store.Observe(run, "uncertain");
                return null;
            }
            string[] ordinary = OrdinaryVisits(run, state.Bookmarks).ToArray();
            string? visit = NextVisit(run, state, ordinary);
            if (visit == null)
            {
                Wait(run, state, ordinary);
                return null;
            }
            await client.RunInstanceAsync(
                new RunWorkflowInstanceRequest
                {
                    BookmarkId = state.Bookmarks.Single(b => b.ActivityInstanceId == visit).Id,
                    Input = input,
                },
                ct
            );
            state = await client.ExportStateAsync(ct);
        }
        return state;
    }

    private string? NextVisit(Run run, WorkflowState state, string[] ordinary)
    {
        string? visit = blocks.ResolvedVisit(run.RunId, ordinary);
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
        blocks.WaitQuestions(run, ordinary, ordinary.Length == state.Bookmarks.Count());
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
        if (!state.Output.ContainsKey("result"))
        {
            store.Observe(run, store.Ambiguous(run.RunId) ? "uncertain" : "failed");
            return;
        }
        store.Observe(
            run,
            "completed",
            state.Output.TryGetValue("result", out object? value) ? WireResult(run, value) : null
        );
    }

    private void ObserveState(Run run, WorkflowState state)
    {
        switch (state.SubStatus)
        {
            case WorkflowSubStatus.Finished when state.Output.TryGetValue(
                "result",
                out object? result
            ) && WireResult(run, result) is { } value:
                store.Observe(run, "completed", value);
                break;
            case WorkflowSubStatus.Cancelled:
                store.Observe(run, store.CancellationOutcome(run.RunId));
                break;
            case WorkflowSubStatus.Interrupted:
                store.Observe(run, store.Ambiguous(run.RunId) ? "uncertain" : "interrupted");
                break;
            case WorkflowSubStatus.Faulted:
                store.Observe(run, store.Ambiguous(run.RunId) ? "uncertain" : "failed");
                break;
            case WorkflowSubStatus.Pending:
            case WorkflowSubStatus.Executing:
            case WorkflowSubStatus.Suspended:
            case WorkflowSubStatus.Finished:
            case WorkflowSubStatus.Cancelling:
            default:
                store.Observe(run, "uncertain");
                break;
        }
    }
}
