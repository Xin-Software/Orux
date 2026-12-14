using System.Text.Json;
using Elsa.Workflows;
using Microsoft.Extensions.AI;
using Orux.Core;
using Orux.Workflows;

namespace Orux.AI;

public abstract partial class CustomModelActivity
{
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
                        ModelTools.ModelParameters(callable.Input, row.ArgumentsFor(binding)),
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
}
