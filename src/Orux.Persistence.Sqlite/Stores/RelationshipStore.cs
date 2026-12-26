namespace Orux.Persistence.Sqlite;

internal sealed class RelationshipStore(SqliteWriteContext db)
{
    internal ExchangeLinksMap ExchangeLinks { get; } = new(db);
    internal RelationshipChangesMap RelationshipChanges { get; } = new(db);
    internal GraphCursorMap GraphCursor { get; } = new(db);
    internal RelationshipReviewsMap RelationshipReviews { get; } = new(db);
    internal DocumentEdgesMap DocumentEdges { get; } = new(db);
}
