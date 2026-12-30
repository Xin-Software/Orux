using Microsoft.Extensions.DependencyInjection;
using Orux.Core;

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
        return services.ToArray();
    }
}

// Only back references in the runtime require deferred resolution.
internal static class DeferredRegistration
{
    internal static void Register(IServiceCollection services)
    {
        services.AddSingleton<IBrainGuidance>(sp => sp.GetRequiredService<BrainGuidance>());
        Add<BrainProfiles>(services);
        Add<DecisionJournal>(services);
        Add<DelegatedTasks>(services);
        Add<DiscoveryCycle>(services);
        Add<ExecutionLifecycle>(services);
        Add<ExperimentReviews>(services);
        Add<IBrainGuidance>(services);
        Add<LearningChanges>(services);
        Add<LedgerBlockState>(services);
        Add<LedgerExecutionRecords>(services);
        Add<LedgerRunLifecycle>(services);
        Add<LedgerToolOperations>(services);
        Add<PersonalLearning>(services);
        Add<PromiseLedger>(services);
        Add<WorkflowCalls>(services);
    }

    private static void Add<T>(IServiceCollection services) where T : class =>
        services.AddSingleton<Func<T>>(sp => sp.GetRequiredService<T>);
}
