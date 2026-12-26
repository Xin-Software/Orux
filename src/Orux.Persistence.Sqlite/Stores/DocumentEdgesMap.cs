namespace Orux.Persistence.Sqlite;

internal sealed class SqliteDocumentEdgesMap(SqliteWriteContext db) : DocumentEdgesMap
{

    internal override List<string> DocumentNeighbours(string seedId, long revision) =>
        db.Query<string>(
            """
            SELECT d.id FROM document_edges e JOIN documents d
                ON d.id=CASE WHEN e.dst=@seedId THEN e.src ELSE e.dst END
            WHERE ((e.dst=@seedId AND e.target_rev=@revision AND e.rev=d.revision)
                OR (e.src=@seedId AND e.rev=@revision AND e.target_rev=d.revision))
                AND d.owner='local' AND d.personal=1
            ORDER BY e.kind='supersedes' AND e.dst=@seedId DESC,e.kind='contradicts' DESC,
                d.rowid DESC
            LIMIT 8
            """,
            new { seedId, revision });

    internal override List<ScopeLinksRow> ScopeLinks(string docId, long revision) =>
        db.Query<ScopeLinksRow>(
            """
            SELECT e.kind,e.dst FROM document_edges e JOIN documents d ON d.id=e.dst
            WHERE e.src=@docId AND e.rev=@revision AND d.revision=e.target_rev
                AND d.personal=1 AND d.owner='local' ORDER BY e.rowid
            """,
            new { docId, revision });
}
