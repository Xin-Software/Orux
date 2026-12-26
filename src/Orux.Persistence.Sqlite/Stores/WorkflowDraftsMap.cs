namespace Orux.Persistence.Sqlite;

internal sealed class SqliteWorkflowDraftsMap(SqliteWriteContext db) : WorkflowDraftsMap
{

    internal override List<DraftRow> Draft(string id) =>
        db.Query<DraftRow>(
            "SELECT revision,basis,design FROM workflow_drafts WHERE id=@id",
            new { id });

    internal override List<string> DraftIds() =>
        db.Query<string>(
            """
            SELECT id FROM workflow_drafts UNION SELECT id FROM workflow_history ORDER BY id
            """);

    internal override int Discard(string id, long revision) =>
        db.Execute(
            "DELETE FROM workflow_drafts WHERE id=@id AND revision=@revision",
            new { id, revision });

    internal override int InsertDraft(string id, long revision, string? basis, string design) =>
        db.Execute(
            """
            INSERT OR REPLACE INTO workflow_drafts(id, revision, basis, design) VALUES(@id,
                @revision,@basis,@design)
            """,
            new { id, revision, basis, design });
}
