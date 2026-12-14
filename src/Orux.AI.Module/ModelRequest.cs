using Orux.Core;
using Orux.Workflows;
using System.Text.Json;
using System.Text.Json.Nodes;
using Elsa.Workflows;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

namespace Orux.AI;

public abstract partial class CallableModelActivity
{
    private async ValueTask<ModelTurn> RequestTurn(
        ActivityExecutionContext c,
        WorkflowRow row,
        List<ChatMessage> messages
    )
    {
        string run = c.ExecutionRunId();
        Catalog catalog = c.GetRequiredService<Catalog>();
        IResourceUse resources = c.GetRequiredService<IResourceUse>();
        WorkflowModel model = c.GetRequiredService<WorkflowModel>();
        using GuardedClient client = model.OpenClient(row, run, c);
        List<AITool> tools = ModelTools.Bind(row, c, catalog, resources, model, run);
        IReadOnlyList<ChatMessage> response;
        string? checkpoint = null;
        if (row.Kind == "Intelligent Dispatch")
        {
            response = (
                await client.GetResponseAsync(
                    messages,
                    new ChatOptions
                    {
                        Tools = tools,
                        ToolMode = tools.Count > 0 ? ChatToolMode.RequireAny : null,
                        AllowMultipleToolCalls = false
                    },
                    OperationTokens.Token(c)
                )
            ).Messages.ToArray();
        }
        else
        {
            // This MAF version supports external declarations alongside locally invoked functions.
            var agent = new ChatClientAgent(
                client,
                new ChatClientAgentOptions
                {
                    ChatOptions = new ChatOptions { Tools = tools },
                    // Agent Framework marks this option experimental. Orux dispatches tools itself.
#pragma warning disable MAAI001
                    EnableInvocableFunctionBypassing = true,
#pragma warning restore MAAI001
                }
            );
            string? prior = c.GetProperty<string>("agentSession")
                ?? model.PriorAgentSession(row, c);
            using JsonDocument? doc = prior == null ? null : JsonDocument.Parse(prior);
            AgentSession session =
                doc == null
                    ? await agent.CreateSessionAsync(OperationTokens.Token(c))
                    : await agent.DeserializeSessionAsync(
                        doc.RootElement,
                        cancellationToken: OperationTokens.Token(c)
                    );
            AgentResponse turn = await agent.RunAsync(
                messages,
                session,
                cancellationToken: OperationTokens.Token(c)
            );
            response = turn.Messages.ToArray();
            checkpoint = (
                await agent.SerializeSessionAsync(
                    session,
                    cancellationToken: OperationTokens.Token(c)
                )
            ).GetRawText();
        }
        if (response.SelectMany(m => m.Contents)
            .OfType<FunctionCallContent>()
            .Any(call => call.Exception != null))
        {
            throw ValueSchema.Error(
                "arguments",
                "The provider returned malformed function arguments."
            );
        }
        return new(response.ToArray(), checkpoint);
    }
}

internal static class ModelTools
{
    internal static List<AITool> Bind(
        WorkflowRow row,
        ActivityExecutionContext c,
        Catalog catalog,
        IResourceUse resources,
        WorkflowModel model,
        string run
    )
    {
        var targets = new Dictionary<string, CallableWorkflow>(StringComparer.Ordinal);
        var tools = new List<AITool>();
        foreach (string grant in row.Tools!)
        {
            if (catalog.TryCallable(grant, out CallableWorkflow? target))
            {
                resources.DemandResource(run, "workflow", target.Name);
                targets.Add(target.Name, target);
                tools.Add(
                    AIFunctionFactory.CreateDeclaration(
                        target.Name,
                        target.Description,
                        ModelParameters(target.Input, row.ArgumentsFor(grant)),
                        null
                    )
                );
            }
            else
                tools.Add(model.Bind(grant, c));
        }
        if (tools.Select(t => t.Name).Distinct().Count() != tools.Count)
            throw new InvalidDataException("duplicate_tool_name");
        return tools;
    }

    internal static JsonElement ModelParameters(
        CallValue input,
        Dictionary<string, ValueBinding>? bound
    )
    {
        JsonElement parameters = input.ToolParameters();
        if (bound == null)
            return parameters;
        JsonObject schema = JsonNode.Parse(parameters.GetRawText())!.AsObject();
        if (schema["enum"] != null)
            throw new InvalidDataException("Cannot project enumerated objects.");
        foreach (string key in bound.Keys)
            schema["properties"]!.AsObject().Remove(key);
        if (schema["required"] is JsonArray required)
            for (int i = required.Count - 1; i >= 0; i--)
                if (bound.ContainsKey(required[i]!.GetValue<string>()))
                    required.RemoveAt(i);
        return JsonSerializer.SerializeToElement(schema);
    }
}
