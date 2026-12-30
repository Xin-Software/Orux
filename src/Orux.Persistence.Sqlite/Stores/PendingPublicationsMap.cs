using System.Text.Json;

namespace Orux.Persistence.Sqlite;

[LedgerTable("PendingPublications")]
internal sealed partial class SqliteWorkflowStore
{
    public WorkflowDraft? PendingDraft(string fileId, string version) =>
        db.Query<PendingDesign>(
            """
            SELECT revision,design FROM pending_publications WHERE id=@fileId AND
                version=@version
            """,
            new { fileId, version }).Select(row => new WorkflowDraft(
                fileId,
                row.Revision,
                version,
                JsonSerializer.Deserialize<JsonElement>(row.Design))).SingleOrDefault();

    private sealed record PendingDesign(long Revision, string Design);

    public int ClearPublication(string id) =>
        db.Execute(
            """
            DELETE FROM pending_publications WHERE id=@id;
            DELETE FROM procedure_decisions WHERE workflow=@id AND decision IS NOT NULL;
            """,
            new { id });

    public int DiscardUnpublished() =>
        db.Execute(
            """
            DELETE FROM pending_publications;
            DELETE FROM procedure_decisions WHERE decision IS NOT NULL
                AND (version IS NOT NULL OR NOT EXISTS (
                    SELECT 1 FROM brain_inbox i WHERE i.run=procedure_decisions.run
                    AND i.state='running'));
            """);

    public int StagePublication(
        DefinitionFile file,
        WorkflowDraft draft,
        Orux.Application.Workflows.ManagedPublication publication) =>
        db.Execute(
            """
            INSERT OR REPLACE INTO pending_publications(id, version, previous, revision, design,
                author, rationale, evidence, created) VALUES(@fileId,@version,@previous,
                @revision,@design,@author,@rationale,@evidence,@created)
            """,
            new
            {
                fileId = file.Id,
                version = file.Version,
                previous = draft.Basis ?? "",
                revision = draft.Revision,
                design = draft.Design.GetRawText(),
                author = publication.Author,
                rationale = publication.Rationale,
                evidence = publication.Evidence,
                created = DateTimeOffset.UtcNow.ToString("O"),
            });
}
