using System.Text.Json;
using Elsa.Workflows;
using Microsoft.Extensions.AI;
using Orux.Core;
using Orux.Workflows;

namespace Orux.AI;

internal static class CustomTools
{
    internal static List<AITool> Declarations(ActivityExecutionContext c, WorkflowRow row)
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
                        row.CallableParameters(binding, callable.Input),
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

    internal static bool StageApproval(
        ActivityExecutionContext c,
        WorkflowRow row,
        FunctionCallContent call,
        string binding,
        int index
    )
    {
        ExecutionResources execution = c.GetRequiredService<Catalog>().Access.Execution;
        IRegisteredTool? registered = execution.ResolveTool(
            c.GetServices<IRegisteredTool>(),
            binding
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
            return true;
        }
        return false;
    }
}

public abstract partial class CustomModelActivity
{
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
        List<AITool> tools = CustomTools.Declarations(c, row);
        List<ChatMessage> messages = ContextMessages.Request(input, row, tools);
        if (c.GetRequiredService<IResourceUse>() is IBrainGuidance guidance
            && guidance.InstructionsFor(c.ExecutionRunId()) is { } identity)
            messages.Insert(0, new(ChatRole.System, identity));
        ChatResponse response = await client.GetResponseAsync(
            messages,
            new ChatOptions { Tools = tools },
            OperationTokens.Token(c)
        );
        if (response.Messages.Count == 0
            || response.Messages.Any(m => m.Role != ChatRole.Assistant))
            throw ValueSchema.Error("response", "Expected assistant response messages.");
        JsonElement reply = ContextMessages.Write(response.Messages);
        return new(
            JsonSerializer.Serialize(
                new ResponseReceipt(reply, response.FinishReason?.Value),
                WorkflowDesign.Json
            ),
            "$custom-model"
        );
    }
}
