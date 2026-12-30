using Microsoft.Extensions.DependencyInjection;

namespace Orux.Application;

public sealed partial class ApplicationRuntime
{
    // A host provider must never dispose the database connection when it releases a reader.
    private readonly ConnectionReads readScope;

    private sealed class ConnectionReads(ILedgerConnection connection)
        : IProjectionScope, IStorageStatistics
    {
        /// <inheritdoc />
        public T Read<T>(Func<T> projection) => connection.Read(projection);

        /// <inheritdoc />
        public StoragePages Read() => connection.Read();
    }

    private static class ReaderRegistration
    {
        internal static void Register(IServiceCollection services)
        {
            Add<IProjectionScope>(services, db => db.readScope);
            Add<IStorageStatistics>(services, db => db.readScope);
            Add<IExecutionChanges>(services, db => db.storage.Writer);
            Add<ILedgerSynchronization>(services, db => db.storage.Writer);
            Add<ITransactionPreview>(services, db => db.storage.Writer);
            Add<ICommitActions>(services, db => db.storage.Writer);
            Add<IMemoryReader>(services, db => db.storage.Writer.Memory);
            Add<IBrainReader>(services, db => db.storage.Writer.Brain);
            Add<ICheckpointReader>(services, db => db.storage.Writer.Checkpoint);
            Add<IContextReader>(services, db => db.storage.Writer.Context);
            Add<IConversationReader>(services, db => db.storage.Writer.Conversation);
            Add<IDiscoveryReader>(services, db => db.storage.Writer.Discovery);
            Add<IDispatchReader>(services, db => db.storage.Writer.Dispatch);
            Add<IDocumentReader>(services, db => db.storage.Writer.Document);
            Add<IExecutionReader>(services, db => db.storage.Writer.Execution);
            Add<IGrantReader>(services, db => db.storage.Writer.Grant);
            Add<IPromiseReader>(services, db => db.storage.Writer.Promise);
            Add<IRelationshipReader>(services, db => db.storage.Writer.Relationship);
            Add<ISessionStateReader>(services, db => db.storage.Writer.Session);
            Add<ITaskReader>(services, db => db.storage.Writer.Task);
            Add<IUsageReader>(services, db => db.storage.Writer.Usage);
            Add<IWorkflowReader>(services, db => db.storage.Writer.Workflow);
        }
    }
}
