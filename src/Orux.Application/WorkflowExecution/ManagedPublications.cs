using Orux.Core;

namespace Orux.Application.WorkflowExecution;

internal sealed class ManagedPublications(
    ICommandBus commands,
    ILedgerSynchronization synchronization) : IManagedPublications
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
}

internal sealed class PublicationPolicy(
    IQueryBus queries,
    GrantAuthority Access,
    ProcedureAuthority Procedures,
    ProcedureAuthorityReader authorityReader)
{
    internal void CheckPublication(ManagedPublication publication, DefinitionFile file)
    {
        string id = file.Id;
        bool create = publication.Create;
        Access.AuthorizeAndAudit(
            publication.Author,
            create ? ProcedureAuthority.CreateOperation : ProcedureAuthority.ReviseOperation,
            id);
        if (create && (publication.BrainRun == null || !authorityReader.Vacant(id)))
            throw new ApiError(409, "workflow_changed");
        if (authorityReader.ProtectedWorkflow(id))
            throw new ApiError(403, "forbidden");
        if (publication.BrainRun is not { } run)
            return;
        if (queries.Get<ProcedureGrantQuery, string>(
            new ProcedureGrantQuery(run, id, create)).Require() != publication.Author)
            throw new ApiError(403, "forbidden");
        Procedures.StageProcedure(run, publication.Author, file);
    }
}
