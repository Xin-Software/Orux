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

    internal static void CheckBatch(
        ActivityExecutionContext c,
        WorkflowRow row,
        FunctionCallContent[] calls
    )
    {
        // Check the entire batch before admitting even its first effect.
        Catalog catalog = c.GetRequiredService<Catalog>();
        var callableNames = (row.Tools ?? [])
            .Select(
                binding =>
                    catalog.TryCallable(binding, out CallableWorkflow? target) ? target.Name : null
            )
            .ToHashSet();
        foreach (FunctionCallContent call in calls)
            Capacity.Check(
                "tool arguments",
                Capacity.Size(JsonSerializer.SerializeToElement(call.Arguments)),
                callableNames.Contains(call.Name)
                    ? Capacity.Current.EnvelopeBytes
                    : Capacity.ToolArgumentBytes
            );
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

internal sealed record CustomResponse(JsonElement Context, string? FinishReason);

internal static class CustomRequest
{
    internal static async ValueTask<OperationOutput> Execute(
        ActivityExecutionContext c,
        WorkflowRow row,
        string input
    )
    {
        if (c.GetProperty<string>("customPhase") == "tool")
            return await CustomFunction.Invoke(c, row, input);
        using GuardedClient client =
            c.GetRequiredService<WorkflowModel>().OpenClient(row, c.ExecutionRunId(), c);
        client.AuthoritativeContext = true;
        client.CompactHistory = false;
        List<AITool> tools = CustomTools.Declarations(c, row);
        List<ChatMessage> messages = ContextMessages.Request(input, row, tools);
        ContextOrigins.Restore(c, messages);
        var options = new ChatOptions { Tools = tools };
        if (c.GetRequiredService<IResourceUse>() is IBrainGuidance guidance
            && guidance.InstructionsFor(c.ExecutionRunId()) is { } identity)
        {
            client.CompactTools = c.GetProperty<bool>("contextRecorded");
            if (client.CompactTools)
                client.UseSections(row.ContextWorkflow?.Sections);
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
        JsonElement reply = CustomContext.Correlate(c, row, response.Messages.ToArray());
        return new(
            JsonSerializer.Serialize(
                new CustomResponse(reply, response.FinishReason?.Value),
                WorkflowDesign.Json
            ),
            "$custom-model"
        );
    }
}

internal static class CustomFunction
{
    internal static IEnumerable<string> Allowed(ActivityExecutionContext c, WorkflowRow row)
    {
        var brain = c.GetRequiredService<IResourceUse>() as IBrainGuidance;
        if (brain?.RestrictedIntegration(c.ExecutionRunId()) == true)
            throw new InvalidDataException("integration_tool_forbidden");
        return (row.Tools ?? []).Where(
            key => row.ChildSessions?.GetValueOrDefault(key)?.Delegate != true
                || brain?.AllowsDelegation(c.ExecutionRunId()) != false
        );
    }

    internal static string? Binding(
        ActivityExecutionContext c,
        WorkflowRow row,
        FunctionCallContent call,
        IEnumerable<string> bindings
    )
    {
        if (ModelTools.Shell(c, row)?.Name == call.Name)
            return null;
        WorkflowModel model = c.GetRequiredService<WorkflowModel>();
        return bindings.SingleOrDefault(key => model.Bind(key, c).Name == call.Name)
            ?? throw ValueSchema.Error("tool", "The response selected an unassigned tool.");
    }

    internal static async ValueTask<OperationOutput> Invoke(
        ActivityExecutionContext c,
        WorkflowRow row,
        string input
    )
    {
        FunctionCallContent call =
            JsonSerializer.Deserialize<FunctionCallContent>(input, WorkflowDesign.Json)!;
        string? binding = c.GetProperty<string>("customToolBinding");
        AIFunction function = binding == null
            ? ModelTools.Shell(c, row) ?? throw new InvalidDataException("shell_unavailable")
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
}
