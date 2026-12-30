using Microsoft.Extensions.DependencyInjection;
using Orux.Core;

namespace Orux.Application.Composition;

internal static class ConversationRegistration
{
    internal static void Register(IServiceCollection services)
    {
        services.AddSingleton<AttentionCapacity>();
        services.AddSingleton<ConversationBlocks>();
        services.AddSingleton<ConversationSettlement>();
        services.AddSingleton<DialogueRecall>();
        services.AddSingleton<DialogueRecording>();
        services.AddSingleton<FocusReplacement>();
        services.AddSingleton<FocusSelection>();
        services.AddSingleton<WorkCheckpoints>();
        services.AddSingleton<DecisionRecovery>();
        services.AddSingleton<SubjectCapture>();
        services.AddSingleton(sp => new BeliefRevision(
            sp.GetRequiredService<ICommandBus>(),
            sp.GetRequiredService<IConversationReader>(),
            sp.GetRequiredService<Catalog>()));
    }
}
