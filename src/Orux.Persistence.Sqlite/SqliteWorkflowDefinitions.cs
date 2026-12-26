using Orux.Core;
using System.Text.Json;

namespace Orux.Persistence.Sqlite;

internal sealed partial class SqliteWorkflowDefinitions(
    SqliteWriteContext writer,
    Action<ManagedPublication, DefinitionFile> checkPublication,
    Action<DefinitionFile> commitProcedure) : IWorkflowDefinitions, IManagedPublications
{
    public List<WorkflowFileReference> Files()
    {
        lock (writer.Sync)
            return writer.Workflow.WorkflowFiles.Files();
    }

    public List<string> CallableRevisions()
    {
        lock (writer.Sync)
            return writer.Workflow.WorkflowRevisions.CallableRevisions();
    }

    public string? RevisionBody(string version)
    {
        lock (writer.Sync)
            return writer.Workflow.WorkflowRevisions.GetBodyByVersion(version) as string;
    }

    public bool IsPublished(string id, string version)
    {
        lock (writer.Sync)
            return writer.Workflow.WorkflowHistory.IsPublished(id, version) != null;
    }

    public void RecordDefinition(DefinitionFile file, bool published) =>
        writer.Write(
            () =>
            {
                writer.Workflow.WriteDefinition(file, published);
                if (published)
                    CompletePublication(file);
                return 0;
            });

    public List<string> HistoryVersions(string id)
    {
        lock (writer.Sync)
            return writer.Workflow.WorkflowHistory.HistoryVersions(id);
    }

    public void RemoveFile(string id) =>
        writer.Write(() => writer.Workflow.WorkflowFiles.Remove(id));

    public List<string> DraftIds()
    {
        lock (writer.Sync)
            return writer.Workflow.WorkflowDrafts.DraftIds();
    }

    public WorkflowDraft? Draft(string id)
    {
        lock (writer.Sync)
            return writer.Workflow.Draft(id);
    }

    public void DiscardDraft(string id, long revision) =>
        writer.Write(
            () =>
        {
            if (writer.Workflow.WorkflowDrafts.Discard(id, revision) != 1)
                throw new ApiError(409, "draft_changed");
            return 0;
        });

    public WorkflowDraft SaveDraft(string id, long expected, string? basis, JsonElement design) =>
        writer.Write(() => writer.Workflow.WriteDraft(id, expected, basis, design));

    public WorkflowDraft PublishDraft(
        DefinitionFile file,
        WorkflowDraft draft) => writer.Write(
            () =>
    {
        writer.Workflow.WriteDefinition(file, true);
        return writer.Workflow.WriteDraft(file.Id, draft.Revision, file.Version, draft.Design);
    });
}
