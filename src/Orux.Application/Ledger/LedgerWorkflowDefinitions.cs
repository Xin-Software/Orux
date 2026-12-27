using Orux.Core;
using System.Text.Json;

namespace Orux.Application.Ledger;

internal sealed partial class LedgerWorkflowDefinitions(
    LedgerSession writer,
    Action<ManagedPublication, DefinitionFile> checkPublication,
    Action<DefinitionFile> commitProcedure) : IWorkflowDefinitions, IManagedPublications
{
    public List<WorkflowFileReference> Files() =>
        writer.Queries.Get<FilesQuery, List<WorkflowFileReference>>(
            new FilesQuery()).Require();

    public List<string> CallableRevisions() =>
        writer.Queries.Get<CallableRevisionsQuery, List<string>>(
            new CallableRevisionsQuery()).Require();

    public string? RevisionBody(string version) =>
        writer.Queries.Get<RevisionBodyQuery, string?>(
            new RevisionBodyQuery(version)).Require();

    public bool IsPublished(string id, string version) =>
        writer.Queries.Get<IsPublishedQuery, bool>(
            new IsPublishedQuery(id, version)).Require();

    public void RecordDefinition(DefinitionFile file, bool published) =>
        _ = writer.Commands.Send<RecordDefinitionCommand, int>(
            new RecordDefinitionCommand(file, published)).Require();

    public List<string> HistoryVersions(string id) =>
        writer.Queries.Get<HistoryVersionsQuery, List<string>>(
            new HistoryVersionsQuery(id)).Require();

    public void RemoveFile(string id) =>
        _ = writer.Commands.Send<RemoveFileCommand, int>(
            new RemoveFileCommand(id)).Require();

    public List<string> DraftIds() =>
        writer.Queries.Get<DraftIdsQuery, List<string>>(
            new DraftIdsQuery()).Require();

    public WorkflowDraft? Draft(string id) =>
        writer.Queries.Get<DraftQuery, WorkflowDraft?>(
            new DraftQuery(id)).Require();

    public void DiscardDraft(string id, long revision) =>
        _ = writer.Commands.Send<DiscardDraftCommand, int>(
            new DiscardDraftCommand(id, revision)).Require();

    public WorkflowDraft SaveDraft(string id, long expected, string? basis, JsonElement design) =>
        writer.Commands.Send<SaveDraftCommand, WorkflowDraft>(
            new SaveDraftCommand(id, expected, basis, design)).Require();

    public WorkflowDraft PublishDraft(
        DefinitionFile file,
        WorkflowDraft draft) => writer.Commands.Send<PublishDraftCommand, WorkflowDraft>(
            new PublishDraftCommand(file, draft)).Require();
}
