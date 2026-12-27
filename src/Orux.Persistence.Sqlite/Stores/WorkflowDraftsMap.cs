using System.Text.Json;

namespace Orux.Persistence.Sqlite;

[LedgerTable("WorkflowDrafts")]
internal sealed partial class SqliteWorkflowStore
{
    public WorkflowRevision Load(string id) =>
        new(id, db.Scalar<long>(
            "SELECT revision FROM workflow_drafts WHERE id=@id",
            new { id }));

    public WorkflowDraft Save(WorkflowRevision current, string? basis, JsonElement design)
    {
        AdvanceClock();
        long revision = Convert.ToInt64(LastRevision());
        TrimClock(revision);
        PutDraft(current.Id, revision, basis, design.GetRawText());
        return new WorkflowDraft(current.Id, revision, basis, design.Clone());
    }

    public WorkflowDraft? Draft(string id) =>
        db.Query<DraftProjection>(
            "SELECT revision,basis,design FROM workflow_drafts WHERE id=@id",
            new { id }).Select(row => new WorkflowDraft(
                id,
                row.Revision,
                row.Basis,
                JsonSerializer.Deserialize<JsonElement>(row.Design))).SingleOrDefault();

    public List<string> DraftIds() =>
        db.Query<string>(
            """
            SELECT id FROM workflow_drafts UNION SELECT id FROM workflow_history ORDER BY id
            """);

    public bool Discard(string id, long revision) =>
        db.Execute(
            "DELETE FROM workflow_drafts WHERE id=@id AND revision=@revision",
            new { id, revision }) == 1;

    private int PutDraft(string id, long revision, string? basis, string design) =>
        db.Execute(
            """
            INSERT OR REPLACE INTO workflow_drafts(id, revision, basis, design) VALUES(@id,
                @revision,@basis,@design)
            """,
            new { id, revision, basis, design });

    /// <summary>Projects draft data from workflow drafts.</summary>
    private sealed class DraftProjection
    {
        /// <summary>Gets the basis.</summary>
        public string? Basis { get; init; }
        /// <summary>Gets the revision.</summary>
        public long Revision { get; init; }
        /// <summary>Gets the design.</summary>
        public string Design { get; init; } = null!;
    }
}
