using Orux.Application.Runs.Commands;
using Orux.Application.Runs.Queries;
using Xin.Libs.Framework;
using Orux.Application.Workflows;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Orux.Workflows;

internal sealed record OperationReceipt(string? Result, Dictionary<string, JsonElement> Properties);

public sealed partial class Execution
{
    private bool HasReceipt(Run run, Bookmark bookmark) =>
        BackgroundBookmark(run, bookmark)
        && checkpoints.Receipt(run.RunId, bookmark.ActivityInstanceId) != null;

    private bool LostJob(Run run, WorkflowState state) =>
        state.Bookmarks.Any(b => BackgroundBookmark(run, b) && !HasReceipt(run, b));

    private void StartJob(
        Run run,
        WorkflowDesign graph,
        string prompt,
        WorkflowState state,
        string id)
    {
        // Isolate the worker from subsequent decisions on the same suspended execution.
        string snapshot = JsonSerializer.Serialize(state, WorkflowDesign.Json);
        _ = RunJob(run, graph, prompt, snapshot, id);
    }

    private async Task RunJob(
        Run run,
        WorkflowDesign graph,
        string prompt,
        string snapshot,
        string id)
    {
        CancellationToken token = lifetime.ApplicationStopping;
        try
        {
            using IServiceScope scope = scopes.CreateScope();
            var turn = new WorkflowExecutionContext(
                run,
                JsonSerializer.Deserialize<WorkflowState>(snapshot, WorkflowDesign.Json)!,
                graph,
                prompt,
                scope.ServiceProvider,
                token);
            ActivityExecutionContext child = turn.ActivityExecutionContexts.Single(c => c.Id == id);
            OperationReceipt receipt;
            try
            {
                await ActivityEvidence.Invoke(child, child.Activity.StartAsync);
                receipt = new(
                    child.GetProperty<string>("operationResult"),
                    child.ParentActivityExecutionContext!.Visit.Properties);
            }
            catch (Exception error) when (!token.IsCancellationRequested)
            {
                log.LogError("Operation {Visit} failed ({Category})", id, error.GetType().Name);
                receipt = new(null, []);
            }
            checkpoints.Complete(run.RunId, id, JsonSerializer.Serialize(receipt));
        }
        catch (Exception error)
        {
            if (token.IsCancellationRequested)
                return;
            log.LogError(
                "Unable to record operation {Visit} ({Category})",
                id,
                error.GetType().Name);
            commands.Observe(run, "uncertain");
        }
    }
}
