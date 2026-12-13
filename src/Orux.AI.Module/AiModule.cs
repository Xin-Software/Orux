using Orux.Core;
using Orux.Workflows;
using Microsoft.Extensions.Configuration;
using Elsa.Extensions;
using Elsa.Features.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Orux.AI;

public sealed class AiModule(params IInferenceProvider[] additionalProviders) : IOruxModule, IProviderConfiguration
{
    private IInferenceProvider[] Providers(ProtectedValues secrets, IConfiguration config) =>
        [new FixtureProvider(), new OpenAIProvider(secrets, config), new OllamaProvider(config), .. additionalProviders];

    public IEnumerable<ProviderSetup> DescribeProviders(IConfiguration configuration) =>
        Providers(new(), configuration).OfType<INamedInferenceProvider>().Select(p => new ProviderSetup(p.Id, p.DefaultEndpoint, p.UsesApiKey));

    public async Task<object> TestConnection(IConfiguration configuration, string name, ProtectedValues secrets)
    {
        using var connections = new ProviderConnections(configuration, Providers(secrets, configuration), secrets);
        return await connections.List(name, true, CancellationToken.None);
    }

    public void ValidateConnections(IConfiguration configuration)
    {
        using var connections = new ProviderConnections(configuration, Providers(new(), configuration), new());
    }

    public void Configure(IServiceCollection services, Catalog catalog, string stateDirectory, IConfiguration config)
    {
        var mode = config["ORUX_PROVIDER"] ?? "fixture";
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
        if (services.Any(s => s.ServiceType == typeof(ILocalToolRunner)))
            catalog.Register("workspace-agent", "orux-workspace-agent-v2");
        var serviceName = new NativeTool(new("tool", "service_name", 1, "v1", "Read the service name"),
            new("object", []), new("string"), "none", "none", (_, run, ledger, _) => Task.FromResult(ledger.ServiceName(run)));
        catalog.AddResource(serviceName.Resource);
        catalog.RegisterTool(serviceName.Resource.Id);
        services.AddSingleton<IRegisteredTool>(serviceName);
        var providers = Providers(catalog.Secrets, config);
        var connections = new ProviderConnections(config, providers, catalog.Secrets);
        connections.Register(catalog);
        services.AddSingleton(_ => connections);
        services.AddSingleton<IModelDiscovery>(sp => sp.GetRequiredService<ProviderConnections>());
        var models = new Models(mode, catalog, config, providers);
        services.AddSingleton(_ => models);
        services.AddSingleton<WorkflowModel>();
        services.AddSingleton<IWorkflowModel>(sp => sp.GetRequiredService<WorkflowModel>());
    }

    public void RegisterActivities(IModule module)
    {
        module.AddWorkflowActivity<CustomInference>(new("Custom Inference", ["text", "model", "tools"], ["done"], ["context"], ["result"], InputSchema: ContextContract.Schema, OutputSchema: ContextResults.Schema));
        module.AddWorkflowActivity<CustomAgent>(new("Custom Agent", ["text", "model", "tools"], ["done"], ["context"], ["result"], InputSchema: ContextContract.Schema, OutputSchema: ContextResults.Schema));
        module.AddWorkflowActivity<CreateContext>(new("Create Context", ["text"], ["done"], ["text"], ["context"], InputSchema: System.Text.Json.JsonSerializer.SerializeToElement(new { type = "string" }), OutputSchema: ContextContract.Schema));
        module.AddWorkflowActivity<AppendContext>(new("Append Context", ["text"], ["done"], ["context"], ["context"], InputSchema: AppendContext.InputSchema, OutputSchema: ContextContract.Schema));
        module.AddWorkflowActivity<SelectContext>(new("Select Context", ["text"], ["done"], ["context"], ["context"], InputSchema: SelectContext.InputSchema, OutputSchema: ContextContract.Schema));
        module.AddWorkflowActivity<ManagedInference>(new("Managed Inference", ["text", "model", "schema"], ["done"], ["prompt"], ["result"]));
        module.AddWorkflowActivity<AuthoredAgent>(new("Managed Agent", ["text", "model", "tools", "memory", "schema"], ["done"], ["task"], ["result"]));
        module.AddWorkflowActivity<IntelligentDispatch>(new("Intelligent Dispatch", ["text", "model", "tools"], ["done"], ["prompt"], ["result"]));
    }
}
