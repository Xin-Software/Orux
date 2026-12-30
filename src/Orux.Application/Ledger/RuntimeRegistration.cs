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
        services.AddSingleton<WorkflowDefinitions>();
        services.AddSingleton<ManagedPublications>();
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
        ReaderServices.Register(services);
        return services.ToArray();
    }
}

internal static class ReaderServices
{
    internal static void Register(IServiceCollection services)
    {
        services.AddSingleton<VisitResolutionReader>();
        services.AddSingleton<WorkspaceAccessReader>();
        services.AddSingleton<ResourceAccessReader>();
        services.AddSingleton<SessionCheckpointReader>();
        services.AddSingleton<InvocationOriginReader>();
        services.AddSingleton<AccountingReader>();
        services.AddSingleton<BeliefRevisionReader>();
        services.AddSingleton<BrainStimulusReader>();
        services.AddSingleton<ConversationAttentionReader>();
        services.AddSingleton<ConversationReader>();
        services.AddSingleton<DiscoveryCycleReader>();
        services.AddSingleton<DocumentRevisionReader>();
        services.AddSingleton<EffortHistoryReader>();
        services.AddSingleton<ExperimentReviewsReader>();
        services.AddSingleton<GrantAccessReader>();
        services.AddSingleton<ProcedureAuthorityReader>();
        services.AddSingleton<PublicationPolicyReader>();
        services.AddSingleton<RecallIndexReader>();
        services.AddSingleton<SessionsReader>();
        services.AddSingleton<ToolOperationsReader>();
        services.AddSingleton<WorkflowPolicyReader>();
    }
}
