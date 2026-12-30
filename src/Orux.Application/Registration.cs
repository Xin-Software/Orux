using Microsoft.Extensions.DependencyInjection;

namespace Orux.Application;

internal static class Registration
{
    internal static void AddApplication(
        this IServiceCollection services, Action<IServiceCollection>? configure = null)
    {
        services.AddScoped<RunCreation>();
        services.AddExecutionReaders();
        services.AddScoped<OutstandingObligationsReader>();
        services.AddScoped<DocumentSearchReader>();
        services.AddScoped<HistoryReader>();
        services.AddScoped<SnapshotReader>();
        services.AddScoped<ActivationReader>();
        services.AddScoped<AttentionReader>();
        services.AddScoped<BeliefsReader>();
        services.AddScoped<HasExplicitRouteReader>();
        services.AddScoped<ComparableEffortReader>();
        services.AddScoped<TaskHistory>();
        services.AddScoped<ExperienceSearch>();
        services.AddScoped<ProcedureEffortReader>();
        services.AddScoped<ProcedureGrantReader>();
        services.AddScoped<PromisesReader>();
        services.AddScoped<ReferencesReader>();
        services.AddMessaging(typeof(Registration).Assembly, configure: configure);
    }
}

internal static class ExecutionReaderRegistration
{
    internal static void AddExecutionReaders(this IServiceCollection services)
    {
        services.AddScoped<ObjectiveProgressReader>();
        services.AddScoped<BrainResourceReader>();
        services.AddScoped<ReflectionEvidence>();
        services.AddScoped<BudgetReader>();
        services.AddScoped<ModelInvocationsReader>();
        services.AddScoped<ToolEvidenceReader>();
        services.AddScoped<ChildInvocationsReader>();
        services.AddScoped<WeeklyAvailabilityReader>();
        services.AddScoped<OccurrencesReader>();
        services.AddScoped<ToolInvocationsReader>();
        services.AddScoped<MetricsReader>();
        services.AddScoped<OccurrenceReader>();
        services.AddScoped<ExecutionDetailsReader>();
        services.AddScoped<InteractionReader>();
        services.AddScoped<AmbiguityReader>();
        services.AddScoped<DiscoveryBudgetAvailableReader>();
        services.AddScoped<ReadInvocationsReader>();
    }
}
