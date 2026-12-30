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

internal sealed partial class SqliteRunMetadataStore(SqliteWriteContext db)
    : IRunMetadataStore;

internal sealed partial class SqliteInvocationStore(SqliteWriteContext db)
    : IInvocationStore;

internal sealed partial class SqliteInteractionStore(SqliteWriteContext db)
    : IInteractionStore;

internal sealed partial class SqliteActivityStore(SqliteWriteContext db)
    : IActivityStore;

internal sealed partial class SqliteWorkflowStateStore(SqliteWriteContext db)
    : IWorkflowStateStore;

internal sealed partial class SqliteEvidenceStore(SqliteWriteContext db)
    : IEvidenceStore;

internal sealed partial class SqliteExternalOperationStore(SqliteWriteContext db)
    : IExternalOperationStore;

internal sealed partial class SqliteRunRecordStore(SqliteWriteContext db)
    : IRunRecordStore;

internal sealed partial class SqliteGrantStore(SqliteWriteContext db)
    : IGrantStore;

internal sealed partial class SqliteMemoryStore(SqliteWriteContext db)
    : IMemoryStore;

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
