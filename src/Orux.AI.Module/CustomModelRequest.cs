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
        List<AITool> tools = ModelTools.Bind(
            row,
            c,
            c.GetRequiredService<Catalog>(),
            c.GetRequiredService<IResourceUse>(),
            c.GetRequiredService<WorkflowModel>(),
            c.ExecutionRunId()
        );
        // Custom activities own execution. Expose only declarations to the provider.
        return tools.Select(Declaration).ToList();
    }

    private static AITool Declaration(AITool tool) => tool is AIFunction function
        ? AIFunctionFactory.CreateDeclaration(
            function.Name,
            function.Description,
            function.JsonSchema,
            null
        )
        : tool;

    internal static RegisteredFunction? Shell(ActivityExecutionContext c, WorkflowRow row)
    {
        if (row is { Kind: "Custom Agent", BrainShell: true }
            && c.GetRequiredService<IResourceUse>() is IBrainGuidance brain
            && !brain.RestrictedIntegration(c.ExecutionRunId())
            && brain.ShellFor(c.ExecutionRunId()) is { } shell)
            return new RegisteredFunction(shell, c);
        return null;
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
            string? binding = c.GetProperty<string>("customToolBinding");
            AIFunction function = binding == null
                ? CustomTools.Shell(c, row) ?? throw new InvalidDataException("shell_unavailable")
                : c.GetRequiredService<WorkflowModel>().Bind(binding, c) as AIFunction
                    ?? throw new InvalidDataException("tool_unavailable");
            if (function.Name != call.Name)
                throw new InvalidDataException("tool_unavailable");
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
        var options = new ChatOptions { Tools = tools };
        if (c.GetRequiredService<IResourceUse>() is IBrainGuidance guidance
            && guidance.InstructionsFor(c.ExecutionRunId()) is { } identity)
        {
            client.CompactTools = row.Kind == "Custom Agent";
            ToolPressure.Apply(
                guidance,
                c.ExecutionRunId(),
                c.GetRequiredService<Catalog>().Limits,
                options,
                messages.ToArray()
            );
            messages.Insert(0, new(ChatRole.System, identity + options.Instructions));
            options.Instructions = null;
        }
        ChatResponse response = await client.GetResponseAsync(
            messages,
            options,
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
