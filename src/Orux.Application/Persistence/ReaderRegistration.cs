using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Orux.Application.Persistence;

internal static class ReaderRegistration
{
    internal static void Register(IServiceCollection services)
    {
        Add<IMemoryReader>(services, db => db.Notes);
        Add<ILedgerReader>(services, db => db);
        Add<IBrainReader>(services, db => db.Brain);
        Add<ICheckpointReader>(services, db => db.Checkpoint);
        Add<IContextReader>(services, db => db.Context);
        Add<IConversationReader>(services, db => db.Conversation);
        Add<IDiscoveryReader>(services, db => db.Discovery);
        Add<IDispatchReader>(services, db => db.Dispatch);
        Add<IDocumentReader>(services, db => db.Document);
        Add<IExecutionReader>(services, db => db.Execution);
        Add<IGrantReader>(services, db => db.Grant);
        Add<IPromiseReader>(services, db => db.Promise);
        Add<IRelationshipReader>(services, db => db.Relationship);
        Add<ISessionStateReader>(services, db => db.Session);
        Add<ITaskReader>(services, db => db.Task);
        Add<IUsageReader>(services, db => db.Usage);
        Add<IWorkflowReader>(services, db => db.Workflow);
    }

    private static void Add<T>(IServiceCollection services, Func<LedgerStorage, T> resolve)
        where T : class =>
        services.TryAddSingleton(sp => resolve(sp.GetRequiredService<LedgerStorage>()));
}
