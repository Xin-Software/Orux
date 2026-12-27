namespace Orux.Persistence.Sqlite;

[AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
internal sealed class LedgerTableAttribute(string name) : Attribute
{
    internal string Name => name;
}

internal sealed partial class SqliteBrainStore(SqliteWriteContext db)
    : IBrainStore;

internal sealed partial class SqliteCheckpointStore(SqliteWriteContext db)
    : ICheckpointStore;

internal sealed partial class SqliteContextStore(SqliteWriteContext db)
    : IContextStore;

internal sealed partial class SqliteConversationStore(SqliteWriteContext db)
    : IConversationStore;

internal sealed partial class SqliteDiscoveryStore(SqliteWriteContext db)
    : IDiscoveryStore;

internal sealed partial class SqliteDispatchStore(SqliteWriteContext db)
    : IDispatchStore;

internal sealed partial class SqliteDocumentStore(SqliteWriteContext db)
    : IDocumentStore;

internal sealed partial class SqliteExecutionStore(SqliteWriteContext db)
    : IExecutionStore;

internal sealed partial class SqliteGrantStore(SqliteWriteContext db)
    : IGrantStore;

internal sealed partial class SqliteMemoryStore(SqliteWriteContext db)
    : IMemoryStore, IMemoryReader;

internal sealed partial class SqlitePromiseStore(SqliteWriteContext db)
    : IPromiseStore;

internal sealed partial class SqliteRelationshipStore(SqliteWriteContext db)
    : IRelationshipStore;

internal sealed partial class SqliteSessionStore(SqliteWriteContext db)
    : ISessionStateStore;

internal sealed partial class SqliteTaskStore(SqliteWriteContext db)
    : ITaskStore;

internal sealed partial class SqliteUsageStore(SqliteWriteContext db)
    : IUsageStore;

internal sealed partial class SqliteWorkflowStore(SqliteWriteContext db)
    : IWorkflowStore;
