using Microsoft.Extensions.DependencyInjection;
using Orux.Core;

namespace Orux.Application.Ledger;

internal static class BrainRegistration
{
    internal static void Register(IServiceCollection services)
    {
        services.AddSingleton<BrainConfiguration>();
        services.AddSingleton<BrainCycle>();
        services.AddSingleton<BrainGuidance>();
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
            sp.GetRequiredService<IExecutionReader>(),
            sp.GetRequiredService<IPromiseReader>(),
            sp.GetRequiredService<IQueryBus>(),
            sp.GetRequiredService<ILedgerSynchronization>(),
            sp.GetRequiredService<ConversationAttention>(),
            sp.GetRequiredService<DocumentLibrary>(),
            sp.GetRequiredService<MemoryRecallIndex>(),
            sp.GetRequiredService<BeliefRevision>(),
            sp.GetRequiredService<WorkflowSubscriptions>(),
            sp.GetRequiredService<LearningReads>()));
        services.AddSingleton(sp => new PromiseLedger(
            sp.GetRequiredService<ICommandBus>(),
            sp.GetRequiredService<IDocumentReader>(),
            sp.GetRequiredService<IPromiseStore>(),
            sp.GetRequiredService<IQueryBus>(),
            sp.GetRequiredService<Catalog>(),
            sp.GetRequiredService<BrainProfiles>(),
            sp.GetRequiredService<SubjectCapture>()));
    }
}
