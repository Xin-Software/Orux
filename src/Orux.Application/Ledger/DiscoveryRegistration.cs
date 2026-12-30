using Microsoft.Extensions.DependencyInjection;
using Orux.Core;

namespace Orux.Application.Ledger;

internal static class DiscoveryRegistration
{
    internal static void Register(IServiceCollection services)
    {
        services.AddSingleton<DiscoveryAssignments>();
        services.AddSingleton<DiscoveryDelivery>();
        services.AddSingleton<DiscoveryEvidence>();
        services.AddSingleton<DiscoveryQueue>();
        services.AddSingleton(sp => new DiscoveryCycle(
            sp.GetRequiredService<IBrainStore>(),
            sp.GetRequiredService<ICommandBus>(),
            sp.GetRequiredService<IConversationReader>(),
            sp.GetRequiredService<IDiscoveryStore>(),
            sp.GetRequiredService<IQueryBus>(),
            sp.GetRequiredService<IRelationshipStore>(),
            sp.GetRequiredService<ConversationAttention>(),
            sp.GetRequiredService<BrainConfiguration>(),
            sp.GetRequiredService<Catalog>(),
            sp.GetRequiredService<MemoryRecallIndex>(),
            sp.GetRequiredService<DiscoveryEvidence>(),
            sp.GetRequiredService<RunSignals>(),
            sp.GetRequiredService<DiscoveryQueue>()));
    }
}
