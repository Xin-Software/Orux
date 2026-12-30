using Microsoft.Extensions.DependencyInjection;

namespace Orux.Application.Ledger;

internal static class RuntimeRegistration
{
    internal static IReadOnlyList<ServiceDescriptor> Shared { get; } = Build();

    private static IReadOnlyList<ServiceDescriptor> Build()
    {
        var services = new ServiceCollection();
        services.AddSingleton<LedgerAccounting>();
        services.AddSingleton<ResourceAccounting>();
        services.AddSingleton<LedgerWorkflowDefinitions>();
        services.AddSingleton<ProcedureAuthority>();
        services.AddSingleton<PublicationPolicy>();
        services.AddSingleton<BrainAdmission>();
        services.AddSingleton<BrainDispositionStore>();
        services.AddSingleton<DecisionJournal>();
        services.AddSingleton<Settlement>();
        RunsRegistration.Register(services);
        SessionsRegistration.Register(services);
        ToolsRegistration.Register(services);
        BrainRegistration.Register(services);
        ConversationRegistration.Register(services);
        MemoryRegistration.Register(services);
        DiscoveryRegistration.Register(services);
        EffortRegistration.Register(services);
        WorkflowRegistration.Register(services);
        return services.ToArray();
    }
}
