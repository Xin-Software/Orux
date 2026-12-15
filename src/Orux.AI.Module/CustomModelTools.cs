using System.Text.Json;
using Elsa.Workflows;
using Elsa.Workflows.Models;
using Microsoft.Extensions.AI;
using Orux.Core;
using Orux.Workflows;

namespace Orux.AI;

public abstract partial class CustomModelActivity
{
    private FunctionCallContent[] Calls(ActivityExecutionContext c) =>
        JsonSerializer.Deserialize<FunctionCallContent[]>(
            c.GetProperty<string>("customCalls")!,
            WorkflowDesign.Json
        )!;

    private FunctionCallContent CurrentCall(ActivityExecutionContext c) =>
        Calls(c)[c.GetProperty<int>("customToolIndex")];

    private async ValueTask ExecuteNextTool(ActivityExecutionContext c)
    {
        WorkflowRow row = Row(c);
        FunctionCallContent[] calls = Calls(c);
        int index = c.GetProperty<int>("customToolIndex");
        if (index == calls.Length)
        {
            c.SetProperty("customCalls", (string?)null);
            c.SetProperty("customRound", c.GetProperty<int>("customRound") + 1);
            await BeforeRequest(c);
            return;
        }
        FunctionCallContent call = calls[index];
        Catalog catalog = c.GetRequiredService<Catalog>();
        var selected = (row.Tools ?? []).Select(
            binding => new
            {
                Binding = binding,
                Callable = catalog.TryCallable(binding, out CallableWorkflow? target)
                    ? target
                    : null
            }
        ).ToArray();
        var callable = selected.SingleOrDefault(t => t.Callable?.Name == call.Name);
        if (callable?.Callable is { } target)
        {
            (JsonElement arguments, JsonElement? delegation) =
                CustomArguments.Resolve(row, callable.Binding, call);
            int round = c.GetProperty<int>("customRound");
            string bookmark =
                WorkflowCall.WaitId(c.ExecutionRunId(), c.Id, round * 1024 + index + 1);
            c.GetRequiredService<IWorkflowInvocations>().BeginCalls(
                c.ExecutionRunId(),
                c.Id,
                bookmark,
                [
                    new(
                        round + "/" + call.CallId,
                        callable.Binding,
                            target.Input.ToolInput(arguments),
                            delegation
                        ),
                ],
                true
            );
            c.CreateBookmark(
                new CreateBookmarkArgs { BookmarkId = bookmark, Callback = ResumeTool }
            );
            return;
        }
        var functions = selected.Where(t => t.Callable == null).Select(
            t => new
            {
                t.Binding,
                Function = c.GetRequiredService<WorkflowModel>().Bind(t.Binding, c)
            }
        );
        var tool = functions.SingleOrDefault(t => t.Function.Name == call.Name)
            ?? throw ValueSchema.Error("tool", "The response selected an unassigned tool.");
        c.SetProperty("customToolBinding", tool.Binding);
        ExecutionResources execution = c.GetRequiredService<Catalog>().Access.Execution;
        IRegisteredTool? registered = execution.ResolveTool(
            c.GetServices<IRegisteredTool>(),
            tool.Binding
        );
        if (registered?.Descriptor.RequiresApproval == true)
        {
            JsonElement arguments = JsonSerializer.SerializeToElement(call.Arguments);
            registered.ValidateInput(arguments);
            string approvalKey =
                c.Id + "/" + c.GetProperty<int>("customRound") + "/" + index + "/" + call.CallId;
            string id = Convert.ToHexStringLower(
                System.Security.Cryptography.SHA256.HashData(
                    System.Text.Encoding.UTF8.GetBytes(approvalKey)
                )
            );
            c.GetRequiredService<IToolOperations>().StageToolApproval(
                c.ExecutionRunId(),
                c.Id,
                row.Id,
                registered.Resource,
                arguments,
                id
            );
            c.SetProperty("customApproval", id);
            c.CreateBookmark(ResumeApproval);
            return;
        }
        c.SetProperty("customApproval", (string?)null);
        c.SetProperty("customPhase", "tool");
        await StartOperation(c, row, JsonSerializer.Serialize(call, WorkflowDesign.Json));
    }

    private async ValueTask ResumeApproval(ActivityExecutionContext c)
    {
        WorkflowRow row = Row(c);
        if (c.GetRequiredService<IBlockState>()
            .QuestionAnswer(c.GetProperty<string>("customApproval")!) != "approve")
        {
            await Fail(c, row, "approval_denied");
            return;
        }
        await ResumeChecked(
            c,
            row,
            async () =>
            {
                c.SetProperty("customPhase", "tool");
                await StartOperation(
                    c,
                    row,
                    JsonSerializer.Serialize(CurrentCall(c), WorkflowDesign.Json)
                );
            }
        );
    }

    private async ValueTask ResumeTool(ActivityExecutionContext c)
    {
        WorkflowRow row = Row(c);
        Invocation receipt = c.GetRequiredService<IWorkflowInvocations>()
            .Consume(c.ExecutionRunId(), c.Id).Single();
        if (receipt.InvalidOutput || receipt.State is "uncertain" or "interrupted")
            throw new InvalidDataException("custom_tool_integrity");
        if (receipt.State != "completed" && receipt.Operational == null)
            throw new InvalidDataException("custom_tool_execution_terminated");
        if (receipt.Operational != null && receipt.State is not ("failed" or "cancelled"))
            throw new InvalidDataException("custom_tool_integrity");
        object result = ToolResult(c, receipt);
        await ResumeChecked(
            c,
            row,
            async () =>
            {
                var content = new FunctionResultContent(CurrentCall(c).CallId, result);
                Append(c, [new(ChatRole.Tool, [content])]);
                c.SetProperty("customToolIndex", c.GetProperty<int>("customToolIndex") + 1);
                await ExecuteNextTool(c);
            }
        );
    }

    private static object ToolResult(ActivityExecutionContext c, Invocation receipt)
    {
        if (receipt.Operational is { } operation)
            return CallableModelActivity.ModelOperation(operation);
        if (receipt.State == "completed" && c.GetRequiredService<Catalog>()
            .TryCallable(receipt.Binding, out CallableWorkflow? target))
            return target.ModelResult(receipt.Outcome, receipt.Output!);
        throw new InvalidDataException("custom_tool_receipt_unavailable");
    }
}

file static class CustomArguments
{
    internal static (JsonElement Arguments, JsonElement? Delegation) Resolve(
        WorkflowRow row,
        string tool,
        FunctionCallContent call
    )
    {
        JsonElement arguments = JsonSerializer.SerializeToElement(call.Arguments);
        JsonElement? delegation = row.SeparateDelegation(tool, ref arguments);
        if (row.ArgumentsFor(tool) is { } bound)
        {
            Dictionary<string, JsonElement> fields =
                arguments.Deserialize<Dictionary<string, JsonElement>>()
                ?? throw ValueSchema.Error("arguments", "Expected an object.");
            if (bound.Keys.Any(fields.ContainsKey))
                throw ValueSchema.Error(
                    "arguments",
                    "A model cannot supply workflow-owned arguments."
                );
            // The configured row already contains visit-resolved trusted literals.
            foreach ((string name, ValueBinding binding) in bound)
            {
                if (binding.Kind != "literal")
                    throw new InvalidDataException("unresolved_trusted_argument");
                fields.Add(name, binding.Value);
            }
            arguments = JsonSerializer.SerializeToElement(fields);
        }
        return (arguments, delegation);
    }
}
