using System.Text.Json;
using System.Text.Json.Nodes;
using Elsa.Extensions;
using Elsa.Workflows;
using Elsa.Workflows.Models;
using Orux.Core;
using Orux.Workflows;

namespace Orux.Hosting;

public sealed partial class AgentRecords
{
    /// <inheritdoc/>
    protected override async ValueTask<bool> Defer(
        ActivityExecutionContext context,
        WorkflowRow row,
        string input
    )
    {
        if (Method.Get(context) != "checkpoint")
            return false;
        string decision = JsonSerializer.Deserialize<string>(input)!;
        if (!decision.TrimStart().StartsWith('{')
            || JsonNode.Parse(decision)?["procedure"] == null)
            return false;
        string run = context.ExecutionRunId();
        ProcedureChanges changes = context.GetRequiredService<ProcedureChanges>();
        WorkflowCall[] calls = await changes.Prepare(run, decision);
        string bookmark = WorkflowCall.WaitId(run, context.Id);
        context.SetProperty("decision", decision);
        context.GetRequiredService<IWorkflowInvocations>().BeginCalls(
            run,
            context.Id,
            bookmark,
            calls
        );
        context.CreateBookmark(
            new CreateBookmarkArgs { BookmarkId = bookmark, Callback = FinishTrials }
        );
        return true;
    }

    private ValueTask FinishTrials(ActivityExecutionContext context) =>
        ResumeChecked(
            context,
            Row(context),
            async () =>
            {
                string run = context.ExecutionRunId();
                string decision = context.GetProperty<string>("decision")!;
                IWorkflowInvocations calls = context.GetRequiredService<IWorkflowInvocations>();
                string verified = await context.GetRequiredService<ProcedureChanges>()
                    .Publish(run, decision, () => calls.Consume(run, context.Id));
                (string result, _) = await Evaluate(context, verified);
                await Follow(context, Row(context), JsonSerializer.Serialize(result), ["done"]);
            }
        );
}
