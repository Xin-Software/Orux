namespace Orux.Persistence.Sqlite;

[LedgerTable("PendingPublications")]
internal sealed partial class SqliteWorkflowStore
{
    public List<CompletePublicationProjection> CompletePublication(
        string fileId,
        string version) =>
        db.Query<CompletePublicationProjection>(
            """
            SELECT revision,design FROM pending_publications WHERE id=@fileId AND
                version=@version
            """,
            new { fileId, version });

    public int DeleteClearPublication(string id) =>
        db.Execute(
            """
            DELETE FROM pending_publications WHERE id=@id;
            DELETE FROM procedure_decisions WHERE workflow=@id AND decision IS NOT NULL;
            """,
            new { id });

    public int DeleteDiscardUnpublished() =>
        db.Execute(
            """
            DELETE FROM pending_publications;
            DELETE FROM procedure_decisions WHERE decision IS NOT NULL
                AND (version IS NOT NULL OR NOT EXISTS (
                    SELECT 1 FROM brain_inbox i WHERE i.run=procedure_decisions.run
                    AND i.state='running'));
            """);

    public int InsertStagePublication(
        string fileId,
        string version,
        string previous,
        long revision,
        string design,
        string author,
        string rationale,
        string evidence,
        string created) =>
        db.Execute(
            """
            INSERT OR REPLACE INTO pending_publications(id, version, previous, revision, design,
                author, rationale, evidence, created) VALUES(@fileId,@version,@previous,
                @revision,@design,@author,@rationale,@evidence,@created)
            """,
            new
            {
                fileId,
                version,
                previous,
                revision,
                design,
                author,
                rationale,
                evidence,
                created,
            });
}
