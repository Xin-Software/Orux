using System.Text.Json;
using Elsa.Workflows;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Orux.Core;
using Orux.Workflows;

namespace Orux.AI;

/// <summary>Describes a registered tool that can be bound to an agent workflow.</summary>
/// <param name="Grant">The grant required to use the tool.</param>
/// <param name="ResourceType">The tool resource type.</param>
/// <param name="ResourceId">The tool resource identifier.</param>
/// <param name="Bind">Binds the tool to the current activity execution context.</param>
public sealed record AgentTool(
    string Grant,
    string ResourceType,
    string ResourceId,
    Func<ActivityExecutionContext, AIFunction> Bind
);

/// <summary>Provides registration helpers for agent tools.</summary>
public static class AgentTools
{
    /// <summary>Registers an agent tool and records its grant in the catalog.</summary>
    public static void AddAgentTool(
        this IServiceCollection services,
        Catalog catalog,
        AgentTool tool
    )
    {
        catalog.RegisterTool(tool.Grant);
        services.AddSingleton(tool);
    }
}

internal sealed class RegisteredFunction(
    IRegisteredTool tool,
    ActivityExecutionContext context
) : AIFunction
{
    internal bool FixtureJson =>
        tool.Descriptor.Implementation == "mxc" || tool.Descriptor.Protocol == "json";
    public override string Name => tool.Descriptor.Name;
    public override string Description => tool.Resource.Description;
    public override JsonElement? ReturnJsonSchema => tool.Descriptor.OutputSchema;
    public override JsonElement JsonSchema => tool.Descriptor.InputSchema;

    protected override async ValueTask<object?> InvokeCoreAsync(
        AIFunctionArguments arguments,
        CancellationToken cancellationToken
    )
    {
        JsonElement args = JsonSerializer.SerializeToElement(arguments);
        string run = context.ExecutionRunId();
        return await tool.InvokeValueAsync(
            args,
            run,
            context.GetRequiredService<IToolOperations>(),
            cancellationToken
        );
    }
}
