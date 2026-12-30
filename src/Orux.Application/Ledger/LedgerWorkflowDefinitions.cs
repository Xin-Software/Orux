using Orux.Core;
using System.Text.Json;

namespace Orux.Application.Ledger;

internal sealed partial class LedgerWorkflowDefinitions(
    ICommandBus commands,
    IQueryBus queries,
    ILedgerSynchronization synchronization,
    IWorkflowStore workflowData,
    PublicationPolicy publications,
    ProcedureAuthority procedures) : IWorkflowDefinitions, IManagedPublications
{
    public List<WorkflowFileReference> Files() =>
        queries.Get<FilesQuery, List<WorkflowFileReference>>(
            new FilesQuery()).Require();

    public List<string> CallableRevisions() =>
        queries.Get<CallableRevisionsQuery, List<string>>(
            new CallableRevisionsQuery()).Require();

    public string? RevisionBody(string version) =>
        queries.Get<RevisionBodyQuery, string?>(
            new RevisionBodyQuery(version)).Require();

    public bool IsPublished(string id, string version) =>
        queries.Get<IsPublishedQuery, bool>(
            new IsPublishedQuery(id, version)).Require();

    public void RecordDefinition(DefinitionFile file, bool published) =>
        _ = commands.Send<RecordDefinitionCommand, int>(
            new RecordDefinitionCommand(file, published)).Require();

    public List<string> HistoryVersions(string id) =>
        queries.Get<HistoryVersionsQuery, List<string>>(
            new HistoryVersionsQuery(id)).Require();

    public void RemoveFile(string id) =>
        _ = commands.Send<RemoveFileCommand, int>(
            new RemoveFileCommand(id)).Require();

    public List<string> DraftIds() =>
        queries.Get<DraftIdsQuery, List<string>>(
            new DraftIdsQuery()).Require();

    public WorkflowDraft? Draft(string id) =>
        queries.Get<DraftQuery, WorkflowDraft?>(
            new DraftQuery(id)).Require();

    public void DiscardDraft(string id, long revision) =>
        _ = commands.Send<DiscardDraftCommand, int>(
            new DiscardDraftCommand(id, revision)).Require();

    public WorkflowDraft SaveDraft(string id, long expected, string? basis, JsonElement design) =>
        commands.Send<SaveDraftCommand, WorkflowDraft>(
            new SaveDraftCommand(id, expected, basis, design)).Require();

    public WorkflowDraft PublishDraft(
        DefinitionFile file,
        WorkflowDraft draft) => commands.Send<PublishDraftCommand, WorkflowDraft>(
            new PublishDraftCommand(file, draft)).Require();
}
