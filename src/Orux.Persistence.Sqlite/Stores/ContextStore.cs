namespace Orux.Persistence.Sqlite;

internal sealed class ContextStore(SqliteWriteContext db)
{
    internal ContextsMap Contexts { get; } = new(db);
    internal RevisionsMap Revisions { get; } = new(db);
    internal ContextValuesMap ContextValues { get; } = new(db);
    internal ReconciledMap Reconciled { get; } = new(db);
    internal RetiredContextsMap RetiredContexts { get; } = new(db);
}
