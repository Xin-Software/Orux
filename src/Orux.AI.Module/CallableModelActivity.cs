using Orux.Core;
using Orux.Workflows;
using System.Text.Json;
using Elsa.Workflows;
using Microsoft.Extensions.AI;

namespace Orux.AI;

/// <summary>
/// Runs model turns with local tools and uses a durable bookmark to wait for workflow calls.
/// </summary>
public abstract partial class CallableModelActivity : DynamicModuleActivity
{
    /// <summary>Defers execution when the model can invoke a workflow.</summary>
    protected override async ValueTask<bool> Defer(
        ActivityExecutionContext context,
        WorkflowRow row,
        string input
    )
    {
        if (row.Kind != "Intelligent Dispatch"
            && row.Tools?.Any(t => t.StartsWith("workflow:", StringComparison.Ordinal)) != true)
            return false;
        List<ChatMessage> messages = context.GetRequiredService<WorkflowModel>()
            .Messages(row, input, context.ExecutionRunId());
        await Turn(context, row, messages, 0);
        return true;
    }

    /// <summary>Invokes the configured model and returns its result on the done port.</summary>
    public override async ValueTask<(string, string)> InvokeAsync(
        ActivityExecutionContext context,
        string input
    ) =>
        (
            await context.GetRequiredService<IWorkflowModel>().Invoke(Row(context), input, context),
            "done"
        );

    private sealed record ModelTurn(ChatMessage[] Messages, string? Checkpoint);

    private async ValueTask Turn(
        ActivityExecutionContext c,
        WorkflowRow row,
        List<ChatMessage> messages,
        int round
    )
    {
        c.SetProperty("operationRound", round);
        if (Operation != null)
        {
            c.SetProperty("modelOperation", true);
            await StartOperation(c, row, JsonSerializer.Serialize(messages, WorkflowDesign.Json));
            return;
        }
        await CompleteTurn(c, row, await RequestTurn(c, row, messages), round);
    }

    internal override async ValueTask<OperationOutput> ExecuteOperation(
        ActivityExecutionContext c,
        string input
    )
    {
        if (!c.GetProperty<bool>("modelOperation"))
            return await base.ExecuteOperation(c, input);
        List<ChatMessage> messages = JsonSerializer.Deserialize<List<ChatMessage>>(
            input,
            WorkflowDesign.Json
        )!;
        string output = JsonSerializer.Serialize(
            await RequestTurn(c, Row(c), messages),
            WorkflowDesign.Json
        );
        return new(output, "$model");
    }

    internal override ValueTask CompleteOperation(
        ActivityExecutionContext c,
        OperationOutput output
    ) =>
        output.Outcome == "$model"
            ? CompleteTurn(
                c,
                Row(c),
                JsonSerializer.Deserialize<ModelTurn>(output.Value, WorkflowDesign.Json)!,
                c.GetProperty<int>("operationRound")
            )
            : base.CompleteOperation(c, output);

}
