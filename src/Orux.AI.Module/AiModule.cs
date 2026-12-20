using System.Text.Json;
using Orux.Core;
using Orux.Workflows;
using Microsoft.Extensions.Configuration;
using Elsa.Features.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Orux.AI;

/// <summary>Registers the AI module's inference providers and workflow activities.</summary>
/// <param name="additionalProviders">Additional inference providers to register.</param>
public sealed class AiModule(params IInferenceProvider[] additionalProviders)
    : IOruxModule, IProviderConfiguration
{
    private IInferenceProvider[] Providers(ProtectedValues secrets, IConfiguration config) =>
        [
            new FixtureProvider(),
            new OpenAIProvider(secrets, config),
            new OllamaProvider(config),
            .. additionalProviders
        ];

    /// <summary>Describes named inference providers and their configuration requirements.</summary>
    public IEnumerable<ProviderSetup> DescribeProviders(IConfiguration configuration) =>
        Providers(new(), configuration)
            .OfType<INamedInferenceProvider>()
            .Select(p => new ProviderSetup(p.Id, p.DefaultEndpoint, p.UsesApiKey));

    /// <summary>Tests the configured connection to the named inference provider.</summary>
    public async Task<object> TestConnection(
        IConfiguration configuration,
        string name,
        ProtectedValues secrets
    )
    {
        using var connections = new ProviderConnections(
            configuration,
            Providers(secrets, configuration),
            secrets
        );
        return await connections.List(name, true, CancellationToken.None);
    }

    /// <summary>Validates the configured inference provider connections.</summary>
    public void ValidateConnections(IConfiguration configuration)
    {
        using var connections = new ProviderConnections(
            configuration,
            Providers(new(), configuration),
            new()
        );
    }

    /// <summary>Registers the AI services, workflows, and native tools.</summary>
    public void Configure(
        IServiceCollection services,
        Catalog catalog,
        string stateDirectory,
        IConfiguration config
    )
    {
        string mode = config["ORUX_PROVIDER"] ?? "fixture";
        catalog.Secrets.Register(config["OPENAI_API_KEY"]);
        catalog.Register("tool-loop", "orux-tool-loop-v2");
        catalog.Register("live-agent", "orux-live-agent-v2");
        catalog.Register("classified", "orux-classified-v2");
        catalog.Register("composed", "orux-composed-v2");
        catalog.Register("synthesized-review", "orux-synthesized-review-v2");
        catalog.Register("routed", "orux-routed-v2");
        catalog.Register("parallel-review", "orux-parallel-review-v2");
        catalog.Register("budget-review", "orux-budget-review-v2");
        catalog.Register("chain", "orux-chain-v2");
        catalog.Register("agent", "orux-agent-v2");
        catalog.Register("inference", "orux-inference-v2");
        if (catalog.ToolGrants.Contains(BuiltInTools.ReadFile)
            && catalog.ToolGrants.Contains(BuiltInTools.ListFiles))
            catalog.Register("workspace-agent", "orux-workspace-agent-v2");
        var serviceName = new NativeTool(
            new("tool", BuiltInTools.ServiceName, 1, "v1", "Read the service name"),
            new("object", []),
            new("string"),
            "none",
            "none",
            (_, run, ledger, _) => Task.FromResult(ledger.ServiceName(run))
        );
        catalog.AddResource(serviceName.Resource);
        catalog.RegisterTool(serviceName.Resource.Id);
        services.AddSingleton<IRegisteredTool>(serviceName);
        IInferenceProvider[] providers = Providers(catalog.Secrets, config);
        var metadata = new ModelCatalogue(stateDirectory);
        var connections = new ProviderConnections(config, providers, catalog.Secrets, metadata);
        connections.Register(catalog);
        services.AddSingleton<Action<IConfiguration>>(next => connections.Reload(next, catalog));
        services.AddSingleton(_ => connections);
        services.AddSingleton<IModelDiscovery>(sp => sp.GetRequiredService<ProviderConnections>());
        var models = new Models(mode, catalog, config, providers, metadata);
        services.AddSingleton(_ => models);
        services.AddSingleton<ModelMessages>();
        services.AddSingleton<WorkflowModel>();
        services.AddSingleton<IWorkflowModel>(sp => sp.GetRequiredService<WorkflowModel>());
    }

    /// <summary>Registers the workflow activities supplied by the AI module.</summary>
    public void RegisterActivities(IModule module) => AiActivities.Register(module);
}

file static class AiActivities
{
    internal static void Register(IModule module)
    {
        module.AddIsolatedActivity<CustomInference>(
            new(
                "Custom Inference",
                ["text", "model", "tools"],
                ["done"],
                ["context"],
                ["result"],
                InputSchema: ContextContract.Schema,
                OutputSchema: ContextResults.Schema
            )
        );
        module.AddIsolatedActivity<CustomAgent>(
            new(
                "Custom Agent",
                ["text", "model", "tools"],
                ["done"],
                ["context"],
                ["result"],
                InputSchema: ContextContract.Schema,
                OutputSchema: ContextResults.Schema
            )
        );
        JsonElement text = JsonSerializer.SerializeToElement(new { type = "string" });
        module.AddIsolatedActivity<LoadText>(
            new(
                "Load Text",
                ["text"],
                ["done"],
                ["text"],
                ["text"],
                InputSchema: text,
                OutputSchema: text
            )
        );
        module.AddIsolatedActivity<LoadSkill>(
            new(
                "Load Skill",
                ["text"],
                ["done"],
                ["skill"],
                ["skills"],
                InputSchema: SkillDefinition.Schema,
                OutputSchema: SkillDefinition.Collection
            )
        );
        module.AddIsolatedActivity<CreateContext>(
            new(
                "Create Context",
                ["text"],
                ["done"],
                ["text"],
                ["context"],
                InputSchema: JsonSerializer.SerializeToElement(new { type = "string" }),
                OutputSchema: ContextContract.Schema
            )
        );
        module.AddIsolatedActivity<AppendContext>(
            new(
                "Append Context",
                ["text"],
                ["done"],
                ["context"],
                ["context"],
                InputSchema: AppendContext.InputSchema,
                OutputSchema: ContextContract.Schema
            )
        );
        module.AddIsolatedActivity<SelectContext>(
            new(
                "Select Context",
                ["text"],
                ["done"],
                ["context"],
                ["context"],
                InputSchema: SelectContext.InputSchema,
                OutputSchema: ContextContract.Schema
            )
        );
        module.AddIsolatedActivity<ManagedInference>(
            new(
                "Managed Inference",
                ["text", "model", "schema"],
                ["done"],
                ["prompt"],
                ["result"]
            )
        );
        module.AddIsolatedActivity<AuthoredAgent>(
            new(
                "Managed Agent",
                ["text", "model", "tools", "memory", "schema"],
                ["done"],
                ["task"],
                ["result"]
            )
        );
        module.AddIsolatedActivity<IntelligentDispatch>(
            new(
                "Intelligent Dispatch",
                ["text", "model", "tools"],
                ["done"],
                ["prompt"],
                ["result"]
            )
        );
    }
}
