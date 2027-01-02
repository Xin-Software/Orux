using Microsoft.Extensions.DependencyInjection;

namespace Orux.Application.Composition;

internal static class DiscoveryRegistration
{
    internal static void Register(IServiceCollection services)
    {
        services.AddSingleton(sp => new DiscoveryAdministration(
            sp.GetRequiredService<ICommandBus>(),
            sp.GetRequiredService<IQueryBus>(),
            sp.GetRequiredService<RunSignals>()));
        services.AddSingleton(sp => new DiscoveryConfiguration(
            sp.GetRequiredService<IBrainStore>(),
            sp.GetRequiredService<IDiscoveryStore>(),
            sp.GetRequiredService<BrainConfiguration>(),
            sp.GetRequiredService<Catalog>(),
            sp.GetRequiredService<DiscoveryQueue>()));
        services.AddSingleton(sp => new DiscoverySignals(
            sp.GetRequiredService<ICommandBus>(),
            sp.GetRequiredService<DiscoveryEvidence>(),
            sp.GetRequiredService<Catalog>()));
        services.AddSingleton<LinkRevision>();
        services.AddSingleton<DiscoveryAssignments>();
        services.AddSingleton<DiscoveryDelivery>();
        services.AddSingleton<DiscoveryEvidence>();
        services.AddSingleton<GraphWriter>();
        services.AddSingleton<DiscoveryQueue>();
    }
}
