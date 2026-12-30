using System.Text.Json;
using Orux.Core;

namespace Orux.Application.Ledger;

internal sealed partial class LedgerWorkflowDefinitions
{
    public void DiscardUnpublished() =>
        _ = commands.Send<DiscardUnpublishedCommand, int>(
            new DiscardUnpublishedCommand()).Require();

    public WorkflowDraft Publish(
        DefinitionFile file,
        WorkflowDraft draft,
        ManagedPublication publication,
        Action replace)
    {
        // Keep the authorization check and file change together. The journal survives a
        // process exit between replacement and the transaction that publishes the revision.
        lock (synchronization.Sync)
        {
            _ = commands.Send<StageWorkflowPublicationCommand, int>(
            new StageWorkflowPublicationCommand(file, draft, publication)).Require();
            try
            {
                replace();
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                _ = commands.Send<DiscardStagedPublicationCommand, int>(
            new DiscardStagedPublicationCommand(file)).Require();
                throw;
            }
            // Replacement succeeded. The staged journal can finish the audit on restart.
            return commands.Send<FinishWorkflowPublicationCommand, WorkflowDraft>(
            new FinishWorkflowPublicationCommand(file)).Require();
        }
    }

    internal int StagePublication(
        DefinitionFile file,
        WorkflowDraft draft,
        ManagedPublication publication)
    {
        publications.CheckPublication(publication, file);
        return workflowData.StagePublication(file, draft, publication);
    }

    internal int ClearPublication(string id) =>
        workflowData.ClearPublication(id);

    internal WorkflowDraft? CompletePublication(DefinitionFile file)
    {
        WorkflowDraft? pending = workflowData.PendingDraft(file.Id, file.Version);
        if (pending == null)
            return null;
        workflowData.CompleteAudit(file.Id);
        procedures.CommitProcedure(file);
        ClearPublication(file.Id);
        return workflowData.WriteDraft(file.Id, pending.Revision, file.Version, pending.Design);
    }
}

internal sealed class PublicationPolicy(
    IQueryBus queries,
    ILedgerSynchronization synchronization,
    IWorkflowReader workflowData,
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
        if (queries.Get<ProcedureGrantQuery, string>(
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
        lock (synchronization.Sync)
            return workflowData.ComparePublication(id, version)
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
