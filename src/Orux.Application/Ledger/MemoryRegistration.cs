using Microsoft.Extensions.DependencyInjection;
using Orux.Core;

namespace Orux.Application.Ledger;

internal static class MemoryRegistration
{
    internal static void Register(IServiceCollection services)
    {
        services.AddSingleton<ActivationContext>();
        services.AddSingleton<ExperimentReviews>();
        services.AddSingleton<LearningChanges>();
        services.AddSingleton<MemoryRecall>();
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
            sp.GetRequiredService<Func<BrainProfiles>>(),
            sp.GetRequiredService<MemoryRecall>(),
            sp.GetRequiredService<Catalog>(),
            sp.GetRequiredService<Func<DiscoveryCycle>>(),
            sp.GetRequiredService<DocumentLibrary>(),
            sp.GetRequiredService<BeliefRevision>(),
            sp.GetRequiredService<Func<LearningChanges>>(),
            sp.GetRequiredService<Func<PersonalLearning>>()));
        services.AddSingleton(sp => new PersonalLearning(
            sp.GetRequiredService<IDocumentStore>(),
            sp.GetRequiredService<DiscoveryCycle>(),
            sp.GetRequiredService<DocumentLibrary>(),
            sp.GetRequiredService<EffortHistory>(),
            sp.GetRequiredService<ReferenceCollection>(),
            sp.GetRequiredService<LearningChanges>()));
        services.AddSingleton(sp => new DocumentLibrary(
            sp.GetRequiredService<ICommandBus>(),
            sp.GetRequiredService<IDocumentReader>(),
            sp.GetRequiredService<IQueryBus>(),
            sp.GetRequiredService<IRelationshipReader>(),
            sp.GetRequiredService<IMemoryReader>()));
    }
}
