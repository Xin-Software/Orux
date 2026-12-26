using System.Text.Json;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed class WorkflowStore(SqliteWriteContext db)
{
    private WorkflowClockMap WorkflowClock { get; } = new(db);
    internal WorkflowDraftsMap WorkflowDrafts { get; } = new(db);
    internal WorkflowFilesMap WorkflowFiles { get; } = new(db);
    internal WorkflowRevisionsMap WorkflowRevisions { get; } = new(db);
    internal ProcedureTrialsMap ProcedureTrials { get; } = new(db);
    internal ProcedureDecisionsMap ProcedureDecisions { get; } = new(db);
    internal PendingPublicationsMap PendingPublications { get; } = new(db);
    internal ManagedPublicationsMap ManagedPublications { get; } = new(db);
    internal WorkflowHistoryMap WorkflowHistory { get; } = new(db);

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
