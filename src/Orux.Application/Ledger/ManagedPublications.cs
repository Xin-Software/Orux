using System.Text.Json;
using Orux.Core;

namespace Orux.Application.Ledger;

internal sealed partial class LedgerWorkflowDefinitions
{
    public void DiscardUnpublished() =>
        _ = writer.Commands.Send<DiscardUnpublishedCommand, int>(
            new DiscardUnpublishedCommand()).Require();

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
            _ = writer.Commands.Send<StageWorkflowPublicationCommand, int>(
            new StageWorkflowPublicationCommand(file, draft, publication)).Require();
            try
            {
                replace();
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                _ = writer.Commands.Send<DiscardStagedPublicationCommand, int>(
            new DiscardStagedPublicationCommand(file)).Require();
                throw;
            }
            // Replacement succeeded. The staged journal can finish the audit on restart.
            return writer.Commands.Send<FinishWorkflowPublicationCommand, WorkflowDraft>(
            new FinishWorkflowPublicationCommand(file)).Require();
        }
    }

    internal int StagePublication(
        DefinitionFile file,
        WorkflowDraft draft,
        ManagedPublication publication)
    {
        checkPublication(publication, file);
        return writer.Workflow.StagePublication(file, draft, publication);
    }

    internal int ClearPublication(string id) =>
        writer.Workflow.ClearPublication(id);

    internal WorkflowDraft? CompletePublication(DefinitionFile file)
    {
        WorkflowDraft? pending = writer.Workflow.PendingDraft(file.Id, file.Version);
        if (pending == null)
            return null;
        writer.Workflow.CompleteAudit(file.Id);
        commitProcedure(file);
        ClearPublication(file.Id);
        return writer.Workflow.WriteDraft(file.Id, pending.Revision, file.Version, pending.Design);
    }
}

internal sealed class PublicationPolicy(
    LedgerSession writer,
    GrantAuthority Access,
    Catalog Catalog,
    ProcedureAuthority Procedures) : IPublicationPolicyProjection
{
    internal void CheckPublication(ManagedPublication publication, DefinitionFile file)
    {
        string id = file.Id;
        bool create = publication.Create;
        Access.AuthorizeAndAudit(
            publication.Author,
            create ? ProcedureAuthority.CreateOperation : ProcedureAuthority.ReviseOperation,
            id);
        if (create && (publication.BrainRun == null || !Procedures.Vacant(id)))
            throw new ApiError(409, "workflow_changed");
        if (Procedures.ProtectedWorkflow(id))
            throw new ApiError(403, "forbidden");
        if (publication.BrainRun is not { } run)
            return;
        if (writer.Queries.Get<ProcedureGrantQuery, string>(
            new ProcedureGrantQuery(run, id, create)).Require() != publication.Author)
            throw new ApiError(403, "forbidden");
        Procedures.StageProcedure(run, publication.Author, file);
    }

    /// <inheritdoc />
    public object ComparePublication(JsonElement data)
    {
        Fields.Object(data, "id", "version");
        string? id = Fields.Text(data, "id", 64);
        string? version = Fields.Text(data, "version", 100);
        lock (writer.Sync)
            return writer.Workflow.ComparePublication(id, version)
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
