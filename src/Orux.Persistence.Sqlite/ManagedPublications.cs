using Orux.Application;
using System.Text.Json;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class SqliteWorkflowDefinitions
{
    public void DiscardUnpublished() =>
        _ = writer.Commands.Send<DiscardUnpublishedCommand, int>(
            new DiscardUnpublishedCommand()).Value;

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
            new StageWorkflowPublicationCommand(file, draft, publication)).Value;
            try
            {
                replace();
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                _ = writer.Commands.Send<DiscardStagedPublicationCommand, int>(
            new DiscardStagedPublicationCommand(file)).Value;
                throw;
            }
            // Replacement succeeded. The staged journal can finish the audit on restart.
            return writer.Commands.Send<FinishWorkflowPublicationCommand, WorkflowDraft>(
            new FinishWorkflowPublicationCommand(file)).Value;
        }
    }

    internal int StagePublication(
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

    internal int ClearPublication(string id) =>
        writer.Workflow.PendingPublications.DeleteClearPublication(id);

    internal WorkflowDraft? CompletePublication(DefinitionFile file)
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

internal sealed class PublicationPolicy(
    SqliteWriteContext writer,
    GrantAuthority Access,
    Catalog Catalog,
    ProcedureAuthority Procedures)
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
            new ProcedureGrantQuery(run, id, create)).Value != publication.Author)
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

internal sealed record DiscardUnpublishedCommand()
    : ICommand<int>;

internal sealed class DiscardUnpublishedHandler(SqliteWriteContext writer)
    : CommandHandler<DiscardUnpublishedCommand, int>
{
    /// <inheritdoc />
    protected override int Execute(DiscardUnpublishedCommand message)
    {
        return writer.Workflow.PendingPublications.DeleteDiscardUnpublished();
    }
}

internal sealed record DiscardStagedPublicationCommand(
    DefinitionFile File)
    : ICommand<int>;

internal sealed class DiscardStagedPublicationHandler(
    SqliteWorkflowDefinitions ledger)
    : CommandHandler<DiscardStagedPublicationCommand, int>
{
    /// <inheritdoc />
    protected override int Execute(DiscardStagedPublicationCommand message)
    {
        DefinitionFile file = message.File;
        return ledger.ClearPublication(file.Id);
    }
}

internal sealed record FinishWorkflowPublicationCommand(
    DefinitionFile File)
    : ICommand<WorkflowDraft>, IRecoverableCommand;

internal sealed class FinishWorkflowPublicationHandler(
    SqliteWriteContext writer,
    SqliteWorkflowDefinitions ledger)
    : CommandHandler<FinishWorkflowPublicationCommand, WorkflowDraft>
{
    /// <inheritdoc />
    protected override WorkflowDraft Execute(FinishWorkflowPublicationCommand message)
    {
        DefinitionFile file = message.File;
        writer.Workflow.WriteDefinition(file, true);
        return ledger.CompletePublication(file)!;
    }
}

internal sealed record StageWorkflowPublicationCommand(
    DefinitionFile File,
    WorkflowDraft Draft,
    ManagedPublication Publication)
    : ICommand<int>;

internal sealed class StageWorkflowPublicationHandler(
    SqliteWorkflowDefinitions ledger)
    : CommandHandler<StageWorkflowPublicationCommand, int>
{
    /// <inheritdoc />
    protected override int Execute(StageWorkflowPublicationCommand message)
    {
        return ledger.StagePublication(message.File, message.Draft, message.Publication);
    }
}

internal sealed record ComparePublicationQuery(JsonElement Data) : IQuery<object>;

internal sealed class ComparePublicationHandler(
    PublicationPolicy ledger) : QueryHandler<ComparePublicationQuery, object>
{
    /// <inheritdoc />
    protected override object Execute(ComparePublicationQuery request) =>
        ledger.ComparePublication(request.Data);
}
