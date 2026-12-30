using Microsoft.Extensions.DependencyInjection;
using Orux.Core;

namespace Orux.Application.Ledger;

internal static class MemoryRegistration
{
    internal static void Register(IServiceCollection services)
    {
        services.AddSingleton<LearningReads>();
        services.AddSingleton<LearningTypes>();
        services.AddSingleton<ActivationContext>();
        services.AddSingleton<ExperimentReviews>();
        services.AddSingleton<LearningChanges>();
        services.AddSingleton<MemoryRecallReader>();
        services.AddSingleton<ReferenceCollection>();
        services.AddSingleton<ReviewQueue>();
        services.AddSingleton(sp => new MemoryRecallIndex(
            sp.GetRequiredService<ICommandBus>(),
            sp.GetRequiredService<IConversationReader>(),
            sp.GetRequiredService<IDiscoveryReader>(),
            sp.GetRequiredService<IDocumentStore>(),
            sp.GetRequiredService<IQueryBus>(),
            sp.GetRequiredService<IRelationshipStore>(),
            sp.GetRequiredService<ILedgerSynchronization>(),
            sp.GetRequiredService<BrainProfiles>(),
            sp.GetRequiredService<Catalog>(),
            sp.GetRequiredService<DiscoveryQueue>(),
            sp.GetRequiredService<RecallIndexReader>()));
        services.AddSingleton(sp => new PersonalLearning(
            sp.GetRequiredService<DocumentLibrary>(),
            sp.GetRequiredService<EffortHistory>(),
            sp.GetRequiredService<ReferenceCollection>(),
            sp.GetRequiredService<LearningReads>(),
            sp.GetRequiredService<DiscoveryQueue>(),
            sp.GetRequiredService<DocumentRevisionReader>()));
        services.AddSingleton(sp => new DocumentLibrary(
            sp.GetRequiredService<ICommandBus>(),
            sp.GetRequiredService<IDocumentReader>(),
            sp.GetRequiredService<IQueryBus>(),
            sp.GetRequiredService<IRelationshipReader>(),
            sp.GetRequiredService<IMemoryReader>(),
            sp.GetRequiredService<DocumentRevisionReader>()));
    }
}
