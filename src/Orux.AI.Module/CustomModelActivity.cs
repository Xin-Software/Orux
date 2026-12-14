using System.Text.Json;
using Elsa.Workflows;
using Elsa.Workflows.Models;
using Microsoft.Extensions.AI;
using Orux.Core;
using Orux.Workflows;

namespace Orux.AI;

// Native owner turns publish Context. Detached operations return individual receipts;
// neither MAF sessions nor function-invocation middleware own a second history.
/// <summary>Runs a custom model turn using the owning workflow context.</summary>
public abstract class CustomModelActivity : DynamicModuleActivity
{
    private sealed record ResponseReceipt(JsonElement Context, string? FinishReason);

    /// <inheritdoc />
    protected override async ValueTask<bool> Defer(
        ActivityExecutionContext c,
        WorkflowRow row,
        string input
    )
    {
        WorkflowValues.WorkingContext(c, row.Id, JsonSerializer.Deserialize<JsonElement>(input));
        c.SetProperty("customRound", 0);
        await BeforeRequest(c);
        return true;
    }

    /// <inheritdoc />
    public override ValueTask<(string Output, string Outcome)> InvokeAsync(
        ActivityExecutionContext context,
        string input
    ) =>
        throw new InvalidOperationException("Custom execution requires native owner turns.");

    private async ValueTask BeforeRequest(ActivityExecutionContext c)
    {
        WorkflowRow row = Row(c);
        if (row.ContextWorkflow is { } manager)
        {
            Catalog catalog = c.GetRequiredService<Catalog>();
            if (manager.Revision != catalog.ToolRevision(manager.Binding))
                throw new InvalidDataException("context_workflow_revision_changed");
            int round = c.GetProperty<int>("customRound");
            string bookmark = WorkflowCall.WaitId(c.ExecutionRunId(), c.Id, round * 1024);
            string context = WorkflowValues.WorkingContext(c, row.Id).GetRawText();
            c.GetRequiredService<IWorkflowInvocations>().BeginCalls(
                c.ExecutionRunId(),
                c.Id,
                bookmark,
                [new("context/" + round, manager.Binding, context)]
            );
            c.CreateBookmark(
                new CreateBookmarkArgs { BookmarkId = bookmark, Callback = ResumeContext }
            );
            return;
        }
        await Request(c);
    }

    private async ValueTask ResumeContext(ActivityExecutionContext c)
    {
        WorkflowRow row = Row(c);
        Invocation receipt = c.GetRequiredService<IWorkflowInvocations>()
            .Consume(c.ExecutionRunId(), c.Id).Single();
        if (receipt.Operational is { } operation)
        {
            if (receipt.InvalidOutput || receipt.State is not ("failed" or "cancelled"))
                throw new InvalidDataException("context_receipt_integrity");
            await Propagate(c, row, operation);
            return;
        }
        if (receipt.InvalidOutput || receipt.State is "uncertain" or "interrupted")
            throw new InvalidDataException("context_receipt_integrity");
        if (receipt.State != "completed")
            throw new InvalidDataException("context_management_execution_terminated");
        if (receipt.Outcome != row.ContextWorkflow!.Outcome)
        {
            await Fail(c, row, "context_management_unsuccessful");
            return;
        }
        await ResumeChecked(
            c,
            row,
            async () =>
            {
                // Replacement, not append. The old Context has no independent session copy.
                JsonElement context = JsonSerializer.Deserialize<JsonElement>(receipt.Output!);
                WorkflowValues.WorkingContext(c, row.Id, context);
                await Request(c);
            }
        );
    }

    private async ValueTask Request(ActivityExecutionContext c)
    {
        WorkflowRow row = Row(c);
        JsonElement current = WorkflowValues.WorkingContext(c, row.Id);
        ContextContract.Validate(current, allowPendingCalls: false);
        c.SetProperty("customPhase", "model");
        await StartOperation(c, row, current.GetRawText());
    }

    private List<AITool> Declarations(ActivityExecutionContext c, WorkflowRow row)
    {
        Catalog catalog = c.GetRequiredService<Catalog>();
        var result = new List<AITool>();
        foreach (string binding in row.Tools ?? [])
        {
            if (catalog.TryCallable(binding, out CallableWorkflow? callable))
            {
                c.GetRequiredService<IResourceUse>().DemandResource(
                    c.ExecutionRunId(),
                    "workflow",
                    callable.Name
                );
                result.Add(
                    AIFunctionFactory.CreateDeclaration(
                        callable.Name,
                        callable.Description,
                        CallableModelActivity.ModelParameters(
                            callable.Input,
                            row.ArgumentsFor(binding)
                        ),
                        null
                    )
                );
            }
            else
            {
                AITool function = c.GetRequiredService<WorkflowModel>().Bind(binding, c);
                // Declarations are data only. The owner selects tools in the execution phase.
                result.Add(
                    AIFunctionFactory.CreateDeclaration(
                        function.Name,
                        function.Description,
                        ((AIFunctionDeclaration)function).JsonSchema,
                        null
                    )
                );
            }
        }
        if (result.Select(t => t.Name).Distinct().Count() != result.Count)
            throw ValueSchema.Error("tools", "Duplicate tool names.");
        return result;
    }

    internal override async ValueTask<OperationOutput> ExecuteOperation(
        ActivityExecutionContext c,
        string input
    )
    {
        WorkflowRow row = Row(c);
        if (c.GetProperty<string>("customPhase") == "tool")
        {
            FunctionCallContent call =
                JsonSerializer.Deserialize<FunctionCallContent>(input, WorkflowDesign.Json)!;
            AIFunction function = c.GetRequiredService<WorkflowModel>()
                .Bind(c.GetProperty<string>("customToolBinding")!, c) as AIFunction
                ?? throw new InvalidDataException("tool_unavailable");
            using var correlation =
                new ToolInvocationScope(c.GetProperty<string>("customApproval"));
            object? value = await function.InvokeAsync(
                new AIFunctionArguments(call.Arguments ?? new Dictionary<string, object?>()),
                OperationTokens.Token(c)
            );
            return new(JsonSerializer.Serialize(value, WorkflowDesign.Json), "$custom-tool");
        }
        using GuardedClient client =
            c.GetRequiredService<WorkflowModel>().OpenClient(row, c.ExecutionRunId(), c);
        client.AuthoritativeContext = true;
        client.CompactHistory = false;
        ChatResponse response = await client.GetResponseAsync(
            ContextMessages.Read(JsonSerializer.Deserialize<JsonElement>(input)),
            new ChatOptions { Tools = Declarations(c, row) },
            OperationTokens.Token(c)
        );
        if (response.Messages.Count == 0
            || response.Messages.Any(m => m.Role != ChatRole.Assistant))
            throw ValueSchema.Error("response", "Expected assistant response messages.");
        JsonElement messages = ContextMessages.Write(response.Messages);
        return new(
            JsonSerializer.Serialize(
                new ResponseReceipt(messages, response.FinishReason?.Value),
                WorkflowDesign.Json
            ),
            "$custom-model"
        );
    }

    internal override async ValueTask CompleteOperation(
        ActivityExecutionContext c,
        OperationOutput output
    )
    {
        WorkflowRow row = Row(c);
        if (output.Outcome == "$custom-tool")
        {
            FunctionCallContent call = CurrentCall(c);
            var result = new FunctionResultContent(
                call.CallId,
                JsonSerializer.Deserialize<JsonElement>(output.Value)
            );
            Append(c, [new(ChatRole.Tool, [result])]);
            c.SetProperty("customToolIndex", c.GetProperty<int>("customToolIndex") + 1);
            await ExecuteNextTool(c);
            return;
        }
        if (output.Outcome != "$custom-model")
            throw new InvalidDataException("invalid_custom_receipt");
        ResponseReceipt receipt =
            JsonSerializer.Deserialize<ResponseReceipt>(output.Value, WorkflowDesign.Json)!;
        IReadOnlyList<ChatMessage> response =
            ContextMessages.Read(receipt.Context, forRequest: false);
        Append(c, response);
        FunctionCallContent[] calls =
            response.SelectMany(m => m.Contents).OfType<FunctionCallContent>().ToArray();
        if (row.Kind == "Custom Inference" || calls.Length == 0)
        {
            string result = JsonSerializer.Serialize(
                new
                {
                    context = WorkflowValues.WorkingContext(c, row.Id),
                    response = new
                    {
                        messages = receipt.Context.GetProperty("messages"),
                        text = string.Concat(response.Select(m => m.Text)),
                        finishReason = receipt.FinishReason
                    }
                }
            );
            await Follow(c, row, result, ["done"]);
            return;
        }
        // Only this settled, newly received response establishes actionable calls.
        // Historical calls in author-supplied Context are never scanned for execution.
        c.SetProperty("customCalls", JsonSerializer.Serialize(calls, WorkflowDesign.Json));
        c.SetProperty("customToolIndex", 0);
        await ExecuteNextTool(c);
    }

    private void Append(ActivityExecutionContext c, IEnumerable<ChatMessage> messages)
    {
        WorkflowRow row = Row(c);
        IReadOnlyList<ChatMessage> prior = ContextMessages.Read(
            WorkflowValues.WorkingContext(c, row.Id),
            forRequest: false
        );
        WorkflowValues.WorkingContext(c, row.Id, ContextMessages.Write(prior.Concat(messages)));
    }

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
            JsonElement arguments = JsonSerializer.SerializeToElement(call.Arguments);
            if (row.ArgumentsFor(callable.Binding) is { } bound)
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
                        target.Input.ToolInput(arguments)
                    )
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
        IRegisteredTool? registered =
            c.GetServices<IRegisteredTool>().SingleOrDefault(t => t.Binding == tool.Binding);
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
        object result = receipt.Operational is { } operation
            ? CallableModelActivity.ModelOperation(operation)
            : receipt.State == "completed" && c.GetRequiredService<Catalog>()
                .TryCallable(receipt.Binding, out CallableWorkflow? target)
                    ? target.ModelResult(receipt.Outcome, receipt.Output!)
                    : throw new InvalidDataException("custom_tool_receipt_unavailable");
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
}

/// <summary>Runs a custom model inference turn.</summary>
[Elsa.Workflows.Attributes.Activity("Orux")]
public sealed class CustomInference : CustomModelActivity;

/// <summary>Runs custom model turns with tool execution.</summary>
[Elsa.Workflows.Attributes.Activity("Orux")]
public sealed class CustomAgent : CustomModelActivity;
