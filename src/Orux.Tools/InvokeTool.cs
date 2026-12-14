using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Elsa.Extensions;
using Elsa.Workflows;
using Elsa.Workflows.Activities.Flowchart.Attributes;
using Elsa.Workflows.Attributes;
using Elsa.Workflows.Models;
using Orux.Core;
using Orux.Workflows;

namespace Orux.Tools;

/// <summary>Executes a registered tool using bound workflow input.</summary>
[Activity("Orux", "Invoke a registered tool with the bound input.", "Invoke Tool")]
[FlowNode("Done")]
public sealed class InvokeTool : DynamicModuleActivity
{
    /// <summary>Gets or sets the registered tool binding.</summary>
    [Input(DefaultValue = "")]
    [StringLength(256)]
    [RegisteredToolReference]
    public Input<string> Tool { get; set; } = default!;

    /// <summary>Defers the activity when the tool needs approval before execution.</summary>
    protected override ValueTask<bool> Defer(
        ActivityExecutionContext context,
        WorkflowRow row,
        string input
    )
    {
        _ = Tool.Get(context);
        using JsonDocument arguments = JsonDocument.Parse(input);
        IRegisteredTool tool = Resolve(context);
        if (!tool.Descriptor.RequiresApproval)
            return ValueTask.FromResult(false);
        tool.ValidateInput(arguments.RootElement);
        context.GetRequiredService<IToolOperations>().StageToolApproval(
            context.ExecutionRunId(),
            context.Id,
            row.Id,
            tool.Resource,
            arguments.RootElement
        );
        context.SetProperty("proposedInput", input);
        context.CreateBookmark(ResumeApproved);
        return ValueTask.FromResult(true);
    }

    private async ValueTask ResumeApproved(ActivityExecutionContext context)
    {
        WorkflowRow row = Row(context);
        if (context.GetRequiredService<IBlockState>().QuestionAnswer(context.Id) != "approve")
        {
            await Fail(context, row, "approval_denied");
            return;
        }
        await ResumeChecked(
            context,
            row,
            async () =>
            {
                if (Operation != null)
                {
                    await StartOperation(
                        context,
                        row,
                        context.GetProperty<string>("proposedInput")!
                    );
                    return;
                }
                (string Output, string Outcome) result = await InvokeAsync(
                    context,
                    context.GetProperty<string>("proposedInput")!
                );
                await Follow(context, row, result.Output, [result.Outcome]);
            }
        );
    }

    private IRegisteredTool Resolve(ActivityExecutionContext context) =>
        context
            .GetServices<IRegisteredTool>()
            .SingleOrDefault(
                item =>
                item.Binding == (Row(context).ToolContract?.Binding ?? Tool.Get(context))
        )
            ?? throw new InvalidDataException("registered_tool_unavailable");

    /// <summary>Invokes the selected tool and returns its result on the Done outcome.</summary>
    public override async ValueTask<(string Output, string Outcome)> InvokeAsync(
        ActivityExecutionContext context,
        string input
    )
    {
        IRegisteredTool tool = Resolve(context);
        using JsonDocument args = JsonDocument.Parse(input);
        string run = context.ExecutionRunId();
        JsonElement result = await tool.InvokeValueAsync(
            args.RootElement,
            run,
            context.GetRequiredService<IToolOperations>(),
            OperationTokens.Token(context)
        );
        return (result.GetRawText(), "Done");
    }
}
