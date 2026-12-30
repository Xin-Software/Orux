using Microsoft.Extensions.DependencyInjection;

namespace Orux.Persistence.Sqlite;

internal static class StoreRegistration
{
    internal static void AddStore<TStore, TReader, TImplementation>(
        this IServiceCollection services)
        where TReader : class
        where TStore : class, TReader
        where TImplementation : class, TStore
    {
        services.AddSingleton<TStore, TImplementation>();
        services.AddSingleton<TReader>(sp => sp.GetRequiredService<TStore>());
    }
}

internal static class ExecutionStores
{
    internal static void Register(IServiceCollection services)
    {
        services.AddStore<IRunMetadataStore, IRunMetadataReader, SqliteRunMetadataStore>();
        services.AddStore<IRunRecordStore, IRunRecordReader, SqliteRunRecordStore>();
        services.AddStore<IActivityStore, IActivityReader, SqliteActivityStore>();
        services.AddStore<IEvidenceStore, IEvidenceReader, SqliteEvidenceStore>();
        services.AddStore<IInvocationStore, IInvocationReader, SqliteInvocationStore>();
        services.AddStore<IInteractionStore, IInteractionReader, SqliteInteractionStore>();
        services.AddStore<
            IExternalOperationStore,
            IExternalOperationReader,
            SqliteExternalOperationStore>();
        services.AddStore<IDispatchStore, IDispatchReader, SqliteDispatchStore>();
    }
}

internal static class WorkflowStores
{
    internal static void Register(IServiceCollection services)
    {
        services.AddStore<IWorkflowStore, IWorkflowReader, SqliteWorkflowStore>();
        services.AddStore<IWorkflowStateStore, IWorkflowStateReader, SqliteWorkflowStateStore>();
        services.AddStore<ICheckpointStore, ICheckpointReader, SqliteCheckpointStore>();
        services.AddStore<ISessionStateStore, ISessionStateReader, SqliteSessionStore>();
        services.AddStore<IUsageStore, IUsageReader, SqliteUsageStore>();
        services.AddStore<IGrantStore, IGrantReader, SqliteGrantStore>();
        services.AddStore<IDocumentStore, IDocumentReader, SqliteDocumentStore>();
    }
}

internal static class CognitionStores
{
    internal static void Register(IServiceCollection services)
    {
        services.AddStore<IBrainStore, IBrainReader, SqliteBrainStore>();
        services.AddStore<IContextStore, IContextReader, SqliteContextStore>();
        services.AddStore<IConversationStore, IConversationReader, SqliteConversationStore>();
        services.AddStore<IDiscoveryStore, IDiscoveryReader, SqliteDiscoveryStore>();
        services.AddStore<IMemoryStore, IMemoryReader, SqliteMemoryStore>();
        services.AddStore<IPromiseStore, IPromiseReader, SqlitePromiseStore>();
        services.AddStore<IRelationshipStore, IRelationshipReader, SqliteRelationshipStore>();
        services.AddStore<ITaskStore, ITaskReader, SqliteTaskStore>();
    }
}
