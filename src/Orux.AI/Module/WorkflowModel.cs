using Orux.Application.Resources.Commands;
using Orux.Application.Accounting;
using Xin.Libs.Framework;
using Orux.Application;
using Orux.Application.Ports;
using Orux.Application.Resources;
using Orux.Application.Workflows;
using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Orux.Workflows;

namespace Orux.AI;

internal sealed partial class WorkflowModel(
    Catalog catalog,
    Models models,
    ProviderConnections connections,
    ModelMessages composer,
    ISessionQueries sessions,
    ISessionCommands checkpoints,
    IResourceUse resources,
    ICommandBus accounting,
    ExecutionLimits runLimits,
    IEnumerable<AgentTool> registrations,
    IEnumerable<IRegisteredTool> registeredTools) : IWorkflowModel
{
    private readonly Dictionary<string, AgentTool> toolsByGrant = registrations
        .Concat(
            registeredTools.Select(
                tool => new AgentTool(
                    tool.Binding,
                    tool.Resource.Type,
                    tool.Resource.Id,
                    c => new RegisteredFunction(tool, c))))
        .ToDictionary(t => t.Grant);

    public async Task<string> Invoke(
        WorkflowRow row,
        string prompt,
        ActivityExecutionContext context)
    {
        string run = context.ExecutionRunId();
        using GuardedClient client = OpenClient(row, run, context);
        List<ChatMessage> messages = await Messages(row, prompt, context);
        string result;
        if (row.Kind == "Managed Inference")
        {
            result = await ModelMessages.ManagedInference(client, messages, context);
        }
        else
        {
            List<AITool> tools = ModelTools.Bind(row, context, catalog, resources, this, run);
            ModelTools.AddSkills(tools, context);
            var agent = new ChatClientAgent(client, tools: tools);
            AgentSession session = await RestoreAgentSession(agent, row, context);
            result = (
                await agent.RunAsync(
                    messages,
                    session,
                    cancellationToken: OperationTokens.Token(context))
            ).Text;
            ValidateResult(row, result);
            if (row.History)
            {
                SaveAgentSession(
                    row,
                    context,
                    await SerializeAgentSession(agent, session, run, OperationTokens.Token(
                        context)));
            }
        }
        ValidateResult(row, result);
        return result;
    }

    private string SessionBinding(WorkflowRow row) => JsonSerializer.Serialize(
        new
        {
            row.Model,
            row.Provider,
            row.ReasoningEffort,
            row.Temperature,
            row.MaxOutputTokens,
            row.ContextBytes,
            revision = row.Provider == null
                ? models.Resolve(row.Model).Resource.Revision
                    : catalog
                        .Resources.Single(r => r.Type == "provider" && r.Id == row.Provider)
                        .Revision,
        });

    internal string? PriorAgentSession(WorkflowRow row, ActivityExecutionContext context)
    {
        if (!row.History)
            return null;
        try
        {
            return sessions.Checkpoint(context.ExecutionRunId(), row.Id, SessionBinding(row));
        }
        catch (InvalidDataException error) when (error.Message == "model_profile_changed")
        {
            accounting.SetReason(context.ExecutionRunId(), error.Message);
            throw;
        }
    }

    internal async ValueTask<AgentSession> RestoreAgentSession(
        ChatClientAgent agent,
        WorkflowRow row,
        ActivityExecutionContext context)
    {
        string? prior = PriorAgentSession(row, context);
        return await AgentHistory.Restore(agent, prior, OperationTokens.Token(context));
    }

    internal ValueTask<string> SerializeAgentSession(
        ChatClientAgent agent,
        AgentSession session,
        string run,
        CancellationToken token,
        bool compactTools = false) => AgentHistory.Serialize(
        agent,
        session,
        run,
        accounting,
        compactTools,
        token);

    internal void SaveAgentSession(
        WorkflowRow row,
        ActivityExecutionContext context,
        string checkpoint)
    {
        if (!row.History)
            return;
        catalog.Secrets.Reject(checkpoint);
        checkpoints.StageCheckpoint(
            context.ExecutionRunId(),
            row.Id,
            SessionBinding(row),
            checkpoint);
    }

    internal AITool Bind(string grant, ActivityExecutionContext context)
    {
        if (catalog.Access.Execution.Tools.TryGetValue(grant, out IRegisteredTool? registered))
        {
            resources.DemandResource(context.ExecutionRunId(), "tool", registered.Resource.Id);
            return new RegisteredFunction(registered, context);
        }
        if (!toolsByGrant.TryGetValue(grant, out AgentTool? tool))
            throw new InvalidDataException("Tool grant unavailable.");
        resources.DemandResource(context.ExecutionRunId(), tool.ResourceType, tool.ResourceId);
        return tool.Bind(context);
    }

    internal Task<List<ChatMessage>> Messages(
        WorkflowRow row,
        string prompt,
        ActivityExecutionContext context) => composer.Messages(row, prompt, context);

    internal void ValidateResult(WorkflowRow row, string result) =>
        ModelMessages.ValidateResult(catalog, row, result);
}

internal sealed class ModelMessages(
    IResourceUse resources,
    Skills skills,
    IBrainGuidance? optionalGuidance = null)
{
    internal static async Task<string> ManagedInference(
        GuardedClient client,
        List<ChatMessage> messages,
        ActivityExecutionContext context)
    {
        ChatResponse response = await client.GetResponseAsync(
            messages,
            cancellationToken: OperationTokens.Token(context));
        if (response.Messages.SelectMany(m => m.Contents).OfType<FunctionCallContent>().Any())
            throw ValueSchema.Error(
                "response",
                "Managed Inference does not execute function calls.");
        return response.Text;
    }

    internal async Task<List<ChatMessage>> Messages(
        WorkflowRow row,
        string prompt,
        ActivityExecutionContext context)
    {
        string run = context.ExecutionRunId();
        Dictionary<string, string> files = row.Kind == "Managed Agent"
            && context.GetServices<IEnvironmentFiles>().Any()
            ? await LoadText.ReadFiles(context, null, row.SkillLoading != "alwaysInclude")
            : [];
        if (row.Schema?.Count > 0)
            prompt +=
                "\nReturn a JSON object with these field types: "
                + JsonSerializer.Serialize(row.Schema);
        var messages = new List<ChatMessage>();
        if (optionalGuidance is { } brain && brain.InstructionsFor(run) is { } identity)
            messages.Add(new(ChatRole.System, identity));
        if (files.Remove("AGENTS.md", out string? guidance))
            messages.Add(new(ChatRole.System, guidance));
        if (row.Instructions != null)
            messages.Add(new(ChatRole.System, row.Instructions));
        if (row.ResponseSchema is { } contract)
        {
            string schema = ValueSchema.Compile(contract).ProviderSchema().GetRawText();
            messages.Add(
                new(ChatRole.System, "Return a JSON value matching this schema: " + schema));
        }
        var assigned = new List<SkillDefinition>();
        foreach (string id in row.Skills ?? [])
        {
            resources.DemandResource(run, "skill", id);
            (Resource Resource, string Content) skill = skills.Read(id);
            resources.RecordResource(run, skill.Resource);
            assigned.Add(new(id, skill.Resource.Description, skill.Content));
        }
        SkillLoading.Inherit(context, row, assigned, files);
        messages.Add(new(ChatRole.User, prompt));
        SkillDefinition[] available = SkillLoading.Prepare(row, messages, assigned.ToArray());
        context.SetProperty(
            "availableSkills",
            available.Length == 0 ? null : JsonSerializer.Serialize(available));
        return messages;
    }

    internal static void ValidateResult(Catalog catalog, WorkflowRow row, string result)
    {
        catalog.Secrets.Reject(result);
        if (row.ResponseSchema is { } schema)
            ValueSchema
                .Compile(schema)
                .Validate(
                    JsonSerializer.Deserialize<JsonElement>(result),
                    policy: Capacity.Current);
        else
            Capacity.Check(
                "value",
                System.Text.Encoding.UTF8.GetByteCount(result),
                Capacity.Current.ValueBytes);
        if (row.Schema?.Count > 0)
        {
            using var doc = JsonDocument.Parse(result);
            foreach ((string key, string type) in row.Schema)
                if (
                    !doc.RootElement.TryGetProperty(key, out JsonElement v)
                    || type switch
                    {
                        "number" => v.ValueKind != JsonValueKind.Number,
                        "boolean" => v.ValueKind
                            is not (JsonValueKind.True or JsonValueKind.False),
                        _ => v.ValueKind != JsonValueKind.String,
                    }
                )
                    throw new InvalidDataException("structured_result_mismatch");
        }
    }
}

/// <summary>Runs an authored agent that can call tools and workflows.</summary>
public sealed class AuthoredAgent : CallableModelActivity;

/// <summary>Uses a model to select the callable workflow to execute.</summary>
public sealed class IntelligentDispatch : CallableModelActivity;

/// <summary>Runs a managed model request without executing function calls.</summary>
public sealed class ManagedInference : DynamicModuleActivity
{
    /// <summary>Invokes the configured model and returns its result on the done port.</summary>
    public override async ValueTask<(string, string)> InvokeAsync(
        ActivityExecutionContext context,
        string input) =>
        (
            await context.GetRequiredService<IWorkflowModel>().Invoke(Row(context), input, context),
            "done");
}

file static class AgentHistory
{
    internal static async ValueTask<AgentSession> Restore(
        ChatClientAgent agent,
        string? prior,
        CancellationToken token)
    {
        using JsonDocument? document = prior == null ? null : JsonDocument.Parse(prior);
        return document == null
            ? await agent.CreateSessionAsync(token)
            : await agent.DeserializeSessionAsync(
                document.RootElement,
                cancellationToken: token);
    }


    internal static async ValueTask<string> Serialize(
        ChatClientAgent agent,
        AgentSession session,
        string run,
        ICommandBus accounting,
        bool compactTools,
        CancellationToken token)
    {
        JsonElement checkpoint =
            await agent.SerializeSessionAsync(session, cancellationToken: token);
        int limit = Capacity.Current.ContextBytes;
        int before = JsonMarshal.GetRawUtf8Value(checkpoint).Length;
        if (before > limit && agent.ChatHistoryProvider is InMemoryChatHistoryProvider provider)
        {
            // The SDK's checkpoint encoding differs from the request encoding.
            // Search only on overflow, using the SDK as the size authority.
            ChatMessage[] messages = provider.GetMessages(session).ToArray();
            Range[] turns = RequestCost.Removable(messages, compactTools).ToArray();
            int low = 1,
                high = turns.Length,
                omitted = 0;
            while (low <= high)
            {
                int count = (low + high) / 2;
                ChatMessage[] retained = RequestCost.Omit(messages, turns.Take(count));
                provider.SetMessages(session, retained.ToList());
                JsonElement candidate = await agent.SerializeSessionAsync(
                    session,
                    cancellationToken: token);
                if (JsonMarshal.GetRawUtf8Value(candidate).Length > limit)
                    low = count + 1;
                else
                {
                    checkpoint = candidate;
                    omitted = messages.Length - retained.Length;
                    high = count - 1;
                }
            }
            if (omitted > 0)
                accounting.RecordCompaction(
                    run,
                    omitted,
                    before,
                    JsonMarshal.GetRawUtf8Value(checkpoint).Length);
        }
        Capacity.Check("checkpoint", JsonMarshal.GetRawUtf8Value(checkpoint).Length, limit);
        return checkpoint.GetRawText();
    }

}
