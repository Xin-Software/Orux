using System.Text.Json;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class SqliteWorkflowDefinitions
{
    public WorkflowDraft Publish(
        DefinitionFile file,
        WorkflowDraft draft,
        ManagedPublication publication,
        Action replace
    ) => writer.Write(
        () =>
        {
            WriteDefinition(file, true);
            WorkflowDraft saved = WriteDraft(file.Id, draft.Revision, file.Version, draft.Design);
            writer.Exec(
                "INSERT INTO managed_publications VALUES($0,$1,$2,$3,$4,$5,$6)",
                file.Id,
                file.Version,
                draft.Basis,
                publication.Author,
                publication.Rationale,
                publication.Evidence,
                DateTimeOffset.UtcNow.ToString("O")
            );
            // Recheck after asynchronous preparation. Serialize replacement with revocation
            // and brain activation so neither can invalidate approval during the rename.
            checkPublication(publication.Author, file.Id);
            replace();
            return saved;
        }
    );
}

public sealed partial class RunStore
{
    private void CheckPublication(string grant, string id)
    {
        CheckGrant(grant, "workflow/manage/revise", id);
        if (writer.Scalar(
            """
            SELECT 1 FROM brain_sessions b JOIN sessions s ON s.id=b.session
            WHERE s.workflow=$0 LIMIT 1
            """,
            id
        ) != null)
            throw new ApiError(403, "forbidden");
    }

    internal object ComparePublication(JsonElement data)
    {
        Fields.Object(data, "id", "version");
        string? id = Fields.Text(data, "id", 64);
        string? version = Fields.Text(data, "version", 100);
        lock (writer.Sync)
            return writer.Rows(
                """
                SELECT previous,author,rationale,evidence,created FROM managed_publications
                WHERE id=$0 AND version=$1 ORDER BY rowid DESC LIMIT 1
                """,
                row => new
                {
                    previous = row.GetString(0),
                    author = row.GetString(1),
                    rationale = row.GetString(2),
                    evidence = row.GetString(3),
                    created = row.GetString(4),
                    version,
                    before = Catalog.DesignFor(row.GetString(0)),
                    after = Catalog.DesignFor(version),
                },
                id,
                version
            ).SingleOrDefault() ?? throw new ApiError(404, "unknown_publication");
    }
}
