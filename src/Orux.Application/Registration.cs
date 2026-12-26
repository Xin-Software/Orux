using Microsoft.Extensions.DependencyInjection;

namespace Orux.Application;

internal static class Registration
{
    internal static void AddApplication(this IServiceCollection services)
    {
        services.AddMessaging(typeof(Registration).Assembly);
        services.AddScoped<ActivationReader>();
        services.AddScoped<AttentionReader>();
        services.AddScoped<BeliefsReader>();
        services.AddScoped<DiscoveryBudgetAvailableReader>();
        services.AddScoped<DocumentReader>();
        services.AddScoped<GetRunReader>();
        services.AddScoped<HasExplicitRouteReader>();
        services.AddScoped<LimitsForAttentionReader>();
        services.AddScoped<ProcedureEffortReader>();
        services.AddScoped<ProcedureGrantReader>();
        services.AddScoped<PromisesReader>();
        services.AddScoped<ReadInvocationsReader>();
        services.AddScoped<ReferencesReader>();
    }
}
