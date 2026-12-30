using Microsoft.Extensions.DependencyInjection;

namespace Orux.Application.Composition;

internal static class MemoryRegistration
{
    internal static void Register(IServiceCollection services)
    {
        services.AddSingleton(sp => new CueIndex(
            sp.GetRequiredService<IDocumentStore>()));
        services.AddSingleton<DialogueIndex>();
        services.AddSingleton<ExchangeTraversal>();
        services.AddSingleton<RelationshipHistory>();
        services.AddSingleton<ReminderPresentation>();
        services.AddSingleton(sp => new ReminderSelection(
            sp.GetRequiredService<ICommandBus>(),
            sp.GetRequiredService<IDocumentStore>(),
            sp.GetRequiredService<IQueryBus>(),
            sp.GetRequiredService<ILedgerSynchronization>(),
            sp.GetRequiredService<BrainProfiles>(),
            sp.GetRequiredService<DiscoveryQueue>(),
            sp.GetRequiredService<IDiscoveryReader>()));
        services.AddSingleton<LearningReads>();
        services.AddSingleton<LearningTypes>();
        services.AddSingleton<ActivationContext>();
        services.AddSingleton<ExperimentReviews>();
        services.AddSingleton<LearningChanges>();
        services.AddSingleton<MemoryRecallReader>();
        services.AddSingleton<ReferenceCollection>();
        services.AddSingleton<ReviewQueue>();
        services.AddSingleton(sp => new PersonalLearning(
            sp.GetRequiredService<IDocumentReader>(),
            sp.GetRequiredService<ExperienceSources>(),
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
