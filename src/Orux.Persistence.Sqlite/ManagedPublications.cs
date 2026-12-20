using System.Text.Json;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class SqliteWorkflowDefinitions
{
    public void DiscardUnpublished() =>
        writer.Write(
            () => writer.Exec(
                """
                DELETE FROM pending_publications;
                DELETE FROM procedure_decisions WHERE decision IS NOT NULL
                    AND (version IS NOT NULL OR NOT EXISTS (
                        SELECT 1 FROM brain_inbox i WHERE i.run=procedure_decisions.run
                        AND i.state='running'));
                """
            )
        );

    public WorkflowDraft Publish(
        DefinitionFile file,
        WorkflowDraft draft,
        ManagedPublication publication,
        Action replace
    )
    {
        // Keep the authorization check and file change together. The journal survives a
        // process exit between replacement and the transaction that publishes the revision.
        lock (writer.Sync)
        {
            writer.Write(() => StagePublication(file, draft, publication));
            try
            {
                replace();
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                writer.Write(() => ClearPublication(file.Id));
                throw;
            }
            return writer.Write(
                () =>
                {
                    WriteDefinition(file, true);
                    return CompletePublication(file)!;
                }
            );
        }
    }

    private int StagePublication(
        DefinitionFile file,
        WorkflowDraft draft,
        ManagedPublication publication
    )
    {
        checkPublication(publication, file);
        return writer.Exec(
            "INSERT OR REPLACE INTO pending_publications VALUES($0,$1,$2,$3,$4,$5,$6,$7,$8)",
            file.Id,
            file.Version,
            draft.Basis ?? "",
            draft.Revision,
            draft.Design.GetRawText(),
            publication.Author,
            publication.Rationale,
            publication.Evidence,
            DateTimeOffset.UtcNow.ToString("O")
        );
    }

    private int ClearPublication(string id) =>
        writer.Exec(
            """
            DELETE FROM pending_publications WHERE id=$0;
            DELETE FROM procedure_decisions WHERE workflow=$0 AND decision IS NOT NULL;
            """,
            id
        );

    private WorkflowDraft? CompletePublication(DefinitionFile file)
    {
        WorkflowDraft? pending = writer.Rows(
            """
            SELECT revision,design FROM pending_publications WHERE id=$0 AND version=$1
            """,
            r => new WorkflowDraft(
                file.Id,
                r.GetInt64(0),
                file.Version,
                JsonSerializer.Deserialize<JsonElement>(r.GetString(1))
            ),
            file.Id,
            file.Version
        ).SingleOrDefault();
        if (pending == null)
            return null;
        writer.Exec(
            """
            INSERT INTO managed_publications
            SELECT id,version,previous,author,rationale,evidence,created
            FROM pending_publications WHERE id=$0
            """,
            file.Id
        );
        commitProcedure(file);
        ClearPublication(file.Id);
        return WriteDraft(file.Id, pending.Revision, file.Version, pending.Design);
    }
}

public sealed partial class RunStore
{
    private void CheckPublication(ManagedPublication publication, DefinitionFile file)
    {
        string id = file.Id;
        bool create = publication.Create;
        CheckGrant(publication.Author, create ? CreateOperation : ReviseOperation, id);
        if (create && (publication.BrainRun == null || !Vacant(id)))
            throw new ApiError(409, "workflow_changed");
        if (ProtectedWorkflow(id))
            throw new ApiError(403, "forbidden");
        if (publication.BrainRun is not { } run)
            return;
        if (ProcedureGrant(run, id, create) != publication.Author)
            throw new ApiError(403, "forbidden");
        StageProcedure(run, publication.Author, file);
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
                    previous = row.GetString(0) is "" ? null : row.GetString(0),
                    author = row.GetString(1),
                    rationale = row.GetString(2),
                    evidence = row.GetString(3),
                    created = row.GetString(4),
                    version,
                    before = row.GetString(0) is "" ? null : Catalog.DesignFor(row.GetString(0)),
                    after = Catalog.DesignFor(version),
                },
                id,
                version
            ).SingleOrDefault() ?? throw new ApiError(404, "unknown_publication");
    }
}
