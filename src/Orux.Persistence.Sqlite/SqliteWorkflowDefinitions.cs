using Orux.Application;
using Orux.Core;
using System.Text.Json;

namespace Orux.Persistence.Sqlite;

internal sealed partial class SqliteWorkflowDefinitions(
    SqliteWriteContext writer,
    Action<ManagedPublication, DefinitionFile> checkPublication,
    Action<DefinitionFile> commitProcedure) : IWorkflowDefinitions, IManagedPublications
{
    public List<WorkflowFileReference> Files() =>
        writer.Queries.Get<FilesQuery, List<WorkflowFileReference>>(
            new FilesQuery()).Value;

    public List<string> CallableRevisions() =>
        writer.Queries.Get<CallableRevisionsQuery, List<string>>(
            new CallableRevisionsQuery()).Value;

    public string? RevisionBody(string version) =>
        writer.Queries.Get<RevisionBodyQuery, string?>(
            new RevisionBodyQuery(version)).Value;

    public bool IsPublished(string id, string version) =>
        writer.Queries.Get<IsPublishedQuery, bool>(
            new IsPublishedQuery(id, version)).Value;

    public void RecordDefinition(DefinitionFile file, bool published) =>
        _ = writer.Commands.Send<RecordDefinitionCommand, int>(
            new RecordDefinitionCommand(file, published)).Value;

    public List<string> HistoryVersions(string id) =>
        writer.Queries.Get<HistoryVersionsQuery, List<string>>(
            new HistoryVersionsQuery(id)).Value;

    public void RemoveFile(string id) =>
        _ = writer.Commands.Send<RemoveFileCommand, int>(
            new RemoveFileCommand(id)).Value;

    public List<string> DraftIds() =>
        writer.Queries.Get<DraftIdsQuery, List<string>>(
            new DraftIdsQuery()).Value;

    public WorkflowDraft? Draft(string id) =>
        writer.Queries.Get<DraftQuery, WorkflowDraft?>(
            new DraftQuery(id)).Value;

    public void DiscardDraft(string id, long revision) =>
        _ = writer.Commands.Send<DiscardDraftCommand, int>(
            new DiscardDraftCommand(id, revision)).Value;

    public WorkflowDraft SaveDraft(string id, long expected, string? basis, JsonElement design) =>
        writer.Commands.Send<SaveDraftCommand, WorkflowDraft>(
            new SaveDraftCommand(id, expected, basis, design)).Value;

    public WorkflowDraft PublishDraft(
        DefinitionFile file,
        WorkflowDraft draft) => writer.Commands.Send<PublishDraftCommand, WorkflowDraft>(
            new PublishDraftCommand(file, draft)).Value;
}

internal sealed record FilesQuery()
    : IQuery<List<WorkflowFileReference>>;

internal sealed class FilesHandler(SqliteWriteContext writer)
    : QueryHandler<FilesQuery, List<WorkflowFileReference>>
{
    /// <inheritdoc />
    protected override List<WorkflowFileReference> Execute(FilesQuery message)
    {
        lock (writer.Sync)
            return writer.Workflow.WorkflowFiles.Files();
    }
}

internal sealed record CallableRevisionsQuery()
    : IQuery<List<string>>;

internal sealed class CallableRevisionsHandler(SqliteWriteContext writer)
    : QueryHandler<CallableRevisionsQuery, List<string>>
{
    /// <inheritdoc />
    protected override List<string> Execute(CallableRevisionsQuery message)
    {
        lock (writer.Sync)
            return writer.Workflow.WorkflowRevisions.CallableRevisions();
    }
}

internal sealed record RevisionBodyQuery(string Version)
    : IQuery<string?>;

internal sealed class RevisionBodyHandler(SqliteWriteContext writer)
    : QueryHandler<RevisionBodyQuery, string?>
{
    /// <inheritdoc />
    protected override string? Execute(RevisionBodyQuery message)
    {
        string version = message.Version;
        lock (writer.Sync)
            return writer.Workflow.WorkflowRevisions.GetBodyByVersion(version) as string;
    }
}

internal sealed record IsPublishedQuery(string Id, string Version)
    : IQuery<bool>;

internal sealed class IsPublishedHandler(SqliteWriteContext writer)
    : QueryHandler<IsPublishedQuery, bool>
{
    /// <inheritdoc />
    protected override bool Execute(IsPublishedQuery message)
    {
        lock (writer.Sync)
            return writer.Workflow.WorkflowHistory.IsPublished(message.Id, message.Version) != null;
    }
}

internal sealed record RecordDefinitionCommand(
    DefinitionFile File,
    bool Published)
    : ICommand<int>;

internal sealed class RecordDefinitionHandler(
    SqliteWriteContext writer,
    SqliteWorkflowDefinitions ledger)
    : CommandHandler<RecordDefinitionCommand, int>
{
    /// <inheritdoc />
    protected override int Execute(RecordDefinitionCommand message)
    {
        writer.Workflow.WriteDefinition(message.File, message.Published);
        if (message.Published)
            ledger.CompletePublication(message.File);
        return 0;
    }
}

internal sealed record HistoryVersionsQuery(string Id)
    : IQuery<List<string>>;

internal sealed class HistoryVersionsHandler(SqliteWriteContext writer)
    : QueryHandler<HistoryVersionsQuery, List<string>>
{
    /// <inheritdoc />
    protected override List<string> Execute(HistoryVersionsQuery message)
    {
        string id = message.Id;
        lock (writer.Sync)
            return writer.Workflow.WorkflowHistory.HistoryVersions(id);
    }
}

internal sealed record RemoveFileCommand(string Id)
    : ICommand<int>;

internal sealed class RemoveFileHandler(SqliteWriteContext writer)
    : CommandHandler<RemoveFileCommand, int>
{
    /// <inheritdoc />
    protected override int Execute(RemoveFileCommand message)
    {
        string id = message.Id;
        return writer.Workflow.WorkflowFiles.Remove(id);
    }
}

internal sealed record DraftIdsQuery()
    : IQuery<List<string>>;

internal sealed class DraftIdsHandler(SqliteWriteContext writer)
    : QueryHandler<DraftIdsQuery, List<string>>
{
    /// <inheritdoc />
    protected override List<string> Execute(DraftIdsQuery message)
    {
        lock (writer.Sync)
            return writer.Workflow.WorkflowDrafts.DraftIds();
    }
}

internal sealed record DraftQuery(string Id)
    : IQuery<WorkflowDraft?>;

internal sealed class DraftHandler(SqliteWriteContext writer)
    : QueryHandler<DraftQuery, WorkflowDraft?>
{
    /// <inheritdoc />
    protected override WorkflowDraft? Execute(DraftQuery message)
    {
        string id = message.Id;
        lock (writer.Sync)
            return writer.Workflow.Draft(id);
    }
}

internal sealed record DiscardDraftCommand(string Id, long Revision)
    : ICommand<int>;

internal sealed class DiscardDraftHandler(SqliteWriteContext writer)
    : CommandHandler<DiscardDraftCommand, int>
{
    /// <inheritdoc />
    protected override int Execute(DiscardDraftCommand message)
    {
        if (writer.Workflow.WorkflowDrafts.Discard(message.Id, message.Revision) != 1)
            throw new ApiError(409, "draft_changed");
        return 0;
    }
}

internal sealed record SaveDraftCommand(
    string Id,
    long Expected,
    string? Basis,
    JsonElement Design)
    : ICommand<WorkflowDraft>;

internal sealed class SaveDraftHandler(SqliteWriteContext writer)
    : CommandHandler<SaveDraftCommand, WorkflowDraft>
{
    /// <inheritdoc />
    protected override WorkflowDraft Execute(SaveDraftCommand message)
    {
        return writer.Workflow.WriteDraft(
            message.Id,
            message.Expected,
            message.Basis,
            message.Design);
    }
}

internal sealed record PublishDraftCommand(
    DefinitionFile File,
    WorkflowDraft Draft)
    : ICommand<WorkflowDraft>;

internal sealed class PublishDraftHandler(SqliteWriteContext writer)
    : CommandHandler<PublishDraftCommand, WorkflowDraft>
{
    /// <inheritdoc />
    protected override WorkflowDraft Execute(PublishDraftCommand message)
    {
        DefinitionFile file = message.File;
        writer.Workflow.WriteDefinition(file, true);
        return writer.Workflow.WriteDraft(
            file.Id,
            message.Draft.Revision,
            file.Version,
            message.Draft.Design);
    }
}
