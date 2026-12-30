using Microsoft.Extensions.DependencyInjection;

namespace Orux.Application.Composition;

internal static class BrainRegistration
{
    internal static void Register(IServiceCollection services)
    {
        services.AddSingleton<BrainConfiguration>();
        services.AddSingleton<BrainCycle>();
        services.AddSingleton<BrainGuidance>();
        services.Share<IBrainGuidance, BrainGuidance>();
        services.AddSingleton<BrainPolicy>();
        services.AddSingleton<DelegatedTasks>();
        services.AddSingleton(sp => new BrainDispatch(
            sp.GetRequiredService<ICommandBus>(),
            sp.GetRequiredService<Catalog>(),
            sp.GetRequiredService<BrainCycle>(),
            sp.GetRequiredService<DiscoveryDelivery>()));
        services.AddSingleton(sp => new BrainInbox(
            sp.GetRequiredService<IBrainReader>(),
            sp.GetRequiredService<ICommandBus>(),
            sp.GetRequiredService<Catalog>()));
        services.AddSingleton(sp => new BrainProfiles(
            sp.GetRequiredService<IBrainReader>(),
            sp.GetRequiredService<ISessionStateStore>(),
            sp.GetRequiredService<Catalog>(),
            sp.GetRequiredService<TaskSessionReader>()));
        services.AddSingleton(sp => new BrainStimulus(
            sp.GetRequiredService<ICommandBus>(),
            sp.GetRequiredService<IQueryBus>(),
            sp.GetRequiredService<ILedgerSynchronization>(),
            sp.GetRequiredService<DialogueRecall>(),
            sp.GetRequiredService<DocumentLibrary>(),
            sp.GetRequiredService<LearningReads>(),
            sp.GetRequiredService<RecallIndexReader>(),
            sp.GetRequiredService<BrainStimulusReader>()));
        services.AddSingleton<CommitmentPlanning>();
        services.AddSingleton<CommitmentSettlement>();
        services.AddSingleton<PredictionRequests>();
        services.AddSingleton<CommitmentReviews>();
    }
}
