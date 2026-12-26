using System.Text.Json;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class SqliteWorkflowDefinitions
{
    public void DiscardUnpublished() =>
        writer.Write(
            () => writer.Workflow.PendingPublications.DeleteDiscardUnpublished());

    public WorkflowDraft Publish(
        DefinitionFile file,
        WorkflowDraft draft,
        ManagedPublication publication,
        Action replace)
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
            // Replacement succeeded. The staged journal can finish the audit on restart.
            return writer.WriteRecoverable(
                () =>
                {
                    writer.Workflow.WriteDefinition(file, true);
                    return CompletePublication(file)!;
                });
        }
    }

    private int StagePublication(
        DefinitionFile file,
        WorkflowDraft draft,
        ManagedPublication publication)
    {
        checkPublication(publication, file);
        return writer.Workflow.PendingPublications.InsertStagePublication(
                   file.Id,
                   file.Version,
                   draft.Basis ?? "",
                   draft.Revision,
                   draft.Design.GetRawText(),
                   publication.Author,
                   publication.Rationale,
                   publication.Evidence,
                   DateTimeOffset.UtcNow.ToString("O"));
    }

    private int ClearPublication(string id) =>
        writer.Workflow.PendingPublications.DeleteClearPublication(id);

    private WorkflowDraft? CompletePublication(DefinitionFile file)
    {
        WorkflowDraft? pending = writer.Workflow.PendingPublications.CompletePublication(
                                file.Id,
                                file.Version).Select(r => new WorkflowDraft(
                                    file.Id,
                                    r.Revision,
                                    file.Version,
JsonSerializer.Deserialize<JsonElement>(r.Design))).SingleOrDefault();
        if (pending == null)
            return null;
        writer.Workflow.ManagedPublications.InsertCompletePublication(file.Id);
        commitProcedure(file);
        ClearPublication(file.Id);
        return writer.Workflow.WriteDraft(file.Id, pending.Revision, file.Version, pending.Design);
    }
}

internal sealed class PublicationQueries(
    SqliteWriteContext writer,
    GrantCommands Access,
    Catalog Catalog,
    ProcedureCommands Procedures)
{
    internal void CheckPublication(ManagedPublication publication, DefinitionFile file)
    {
        string id = file.Id;
        bool create = publication.Create;
        Access.CheckGrant(
            publication.Author,
            create ? ProcedureCommands.CreateOperation : ProcedureCommands.ReviseOperation,
            id);
        if (create && (publication.BrainRun == null || !Procedures.Vacant(id)))
            throw new ApiError(409, "workflow_changed");
        if (Procedures.ProtectedWorkflow(id))
            throw new ApiError(403, "forbidden");
        if (publication.BrainRun is not { } run)
            return;
        if (Procedures.ProcedureGrant(run, id, create) != publication.Author)
            throw new ApiError(403, "forbidden");
        Procedures.StageProcedure(run, publication.Author, file);
    }

    internal object ComparePublication(JsonElement data)
    {
        Fields.Object(data, "id", "version");
        string? id = Fields.Text(data, "id", 64);
        string? version = Fields.Text(data, "version", 100);
        lock (writer.Sync)
            return writer.Workflow.ManagedPublications.ComparePublication(id, version)
                .Select(row => new
                {
                    previous = row.Previous is "" ? null : row.Previous,
                    author = row.Author,
                    rationale = row.Rationale,
                    evidence = row.Evidence,
                    created = row.Created,
                    version,
                    before = row.Previous is "" ? null : Catalog.DesignFor(row.Previous),
                    after = Catalog.DesignFor(version),
                }).SingleOrDefault() ?? throw new ApiError(404, "unknown_publication");
    }
}
