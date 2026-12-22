using System.Text.Json;
using Elsa.Workflows;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Orux.Core;
using Orux.Workflows;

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
        ModelTools.AddSkills(tools, c);
        if (row.Kind == "Managed Agent" && resources is IBrainGuidance brain)
        {
            client.CompactTools = brain.InstructionsFor(run) != null;
            client.PrepareTools = (options, history) =>
                ToolPressure.Apply(brain, run, catalog.Limits, options, history);
        }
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
                        AllowMultipleToolCalls = false,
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
            if (catalog.Limits.Weekly != null && agent.ChatClient
                .GetService<FunctionInvokingChatClient>() is { } functions)
                functions.MaximumIterationsPerRequest = catalog.Limits.Calls + 1;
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
            checkpoint = await model.SerializeAgentSession(
                agent,
                session,
                run,
                OperationTokens.Token(c),
                client.CompactTools
            );
        }
        if (
            response
                .SelectMany(m => m.Contents)
                .OfType<FunctionCallContent>()
                .Any(call => call.Exception != null)
                )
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
    internal static void AddSkills(List<AITool> tools, ActivityExecutionContext c)
    {
        if (c.GetProperty<string>("availableSkills") is { } skills)
            SkillLoading.AddTool(
                tools,
                JsonSerializer.Deserialize<SkillDefinition[]>(skills)!,
                c
            );
    }

    internal static RegisteredFunction? Shell(ActivityExecutionContext c, WorkflowRow row)
    {
        if (row is { Kind: "Managed Agent" or "Custom Agent", BrainShell: true }
            && c.GetRequiredService<IResourceUse>() is IBrainGuidance brain
            && !brain.RestrictedIntegration(c.ExecutionRunId())
            && brain.ShellFor(c.ExecutionRunId()) is { } shell)
            return new RegisteredFunction(shell, c);
        return null;
    }

    private static string Description(CallableWorkflow target, bool independent) =>
        independent ? "Delegate and return an acceptance receipt. " + target.Description
            : target.Description;

    internal static List<AITool> Bind(
        WorkflowRow row,
        ActivityExecutionContext c,
        Catalog catalog,
        IResourceUse resources,
        WorkflowModel model,
        string run
    )
    {
        var access = resources as IBrainGuidance;
        var tools = new List<AITool>();
        if (access?.RestrictedIntegration(run) == true)
            return tools;
        if (Shell(c, row) is { } shell)
            tools.Add(shell);
        foreach (string grant in row.Tools ?? [])
        {
            if (catalog.TryCallable(grant, out CallableWorkflow? target))
            {
                bool independent = row.ChildSessions?.GetValueOrDefault(grant)?.Delegate == true;
                if (independent && access?.AllowsDelegation(run) == false)
                    continue;
                resources.DemandResource(run, "workflow", target.Name);
                tools.Add(
                    AIFunctionFactory.CreateDeclaration(
                        target.Name,
                        Description(target, independent),
                        row.CallableParameters(grant, target.Input),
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
}
