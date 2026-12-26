using System.Text.Json;
using Orux.Core;

namespace Orux.Application.Ledger;

internal sealed class WorkflowStore(LedgerSession db)
{
    private WorkflowClockMap WorkflowClock => db.Storage.Workflow.WorkflowClock;
    internal WorkflowDraftsMap WorkflowDrafts => db.Storage.Workflow.WorkflowDrafts;
    internal WorkflowFilesMap WorkflowFiles => db.Storage.Workflow.WorkflowFiles;
    internal WorkflowRevisionsMap WorkflowRevisions => db.Storage.Workflow.WorkflowRevisions;
    internal ProcedureTrialsMap ProcedureTrials => db.Storage.Workflow.ProcedureTrials;
    internal ProcedureDecisionsMap ProcedureDecisions => db.Storage.Workflow.ProcedureDecisions;
    internal PendingPublicationsMap PendingPublications => db.Storage.Workflow.PendingPublications;
    internal ManagedPublicationsMap ManagedPublications => db.Storage.Workflow.ManagedPublications;
    internal WorkflowHistoryMap WorkflowHistory => db.Storage.Workflow.WorkflowHistory;

    internal void WriteDefinition(DefinitionFile file, bool published)
    {
        WorkflowRevisions.RecordDefinition(file.Version, file.Id, file.Body);
        if (published)
        {
            WorkflowFiles.RecordDefinition(file.Id, file.Version, file.Path);
            WorkflowHistory.RecordDefinition(
                file.Id,
                file.Version,
                DateTimeOffset.UtcNow.ToString("O"));
        }
    }

    internal WorkflowDraft WriteDraft(string id, long expected, string? basis, JsonElement design)
    {
        WorkflowDraft? current = Draft(id);
        if ((current?.Revision ?? 0) != expected)
            throw new ApiError(409, "draft_changed");
        WorkflowClock.InsertDraft();
        long revision = Convert.ToInt64(WorkflowClock.LastRevision());
        WorkflowClock.TrimClock(revision);
        WorkflowDrafts.InsertDraft(id, revision, basis, design.GetRawText());
        return new WorkflowDraft(id, revision, basis, design.Clone());
    }

    internal WorkflowDraft? Draft(string id)
    {
        WorkflowDraftsMap.DraftRow? row = WorkflowDrafts.Draft(id).SingleOrDefault();
        return row == null ? null : new WorkflowDraft(
            id,
            row.Revision,
            row.Basis,
            JsonSerializer.Deserialize<JsonElement>(row.Design));
    }
}
