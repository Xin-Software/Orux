namespace Orux.Persistence.Sqlite;

internal sealed class BrainOriginsMap(SqliteWriteContext db)
{
    internal sealed class BrainResourcesRow
    {
        internal string? Environment { get; init; }
        internal string? Revision { get; init; }
        internal string? Parent { get; init; }
        internal string? Item { get; init; }
        internal string Id { get; init; } = null!;
        internal string Workflow { get; init; } = null!;
        internal string Version { get; init; } = null!;
        internal string State { get; init; } = null!;
        internal string Created { get; init; } = null!;
        internal string Updated { get; init; } = null!;
        internal string Run { get; init; } = null!;
        internal string Event { get; init; } = null!;
        internal string Layer { get; init; } = null!;
    }

    internal sealed class FindInitiatorRow
    {
        internal string Event { get; init; } = null!;
        internal string Run { get; init; } = null!;
    }

    internal List<BrainResourcesRow> BrainResources(
        string? eventArg,
        string? item,
        string? id,
        string? layer,
        string? cursor) =>
        db.Query<BrainResourcesRow>(
            """
            WITH origins AS (
                SELECT o.run,o.event,NULL item,'foreground' layer FROM brain_origins o
                WHERE o.discovery_item IS NULL
                UNION ALL
                SELECT d.run,q.origin,d.discovery_item,'discovery'
                FROM brain_origins d JOIN discovery_items q ON q.id=d.discovery_item
            )
            SELECT r.id,r.workflow,r.version,r.state,r.created,r.updated,e.environment,
                e.environment_revision AS Revision,i.parent,o.run,o.event,o.item,o.layer
            FROM origins o JOIN run_lineage l ON l.ancestor=o.run
            JOIN runs r ON r.id=l.child
            LEFT JOIN invocations i ON i.child=r.id
            LEFT JOIN sessions e ON e.id=r.session AND e.environment IS NOT NULL
            WHERE (@eventArg IS NULL OR o.event=@eventArg OR EXISTS(
                SELECT 1 FROM discovery_members WHERE event=@eventArg AND item=o.item))
                AND (@item IS NULL OR o.item=@item)
                AND (@id IS NULL OR r.id=@id) AND (@layer IS NULL OR o.layer=@layer)
                AND (@cursor IS NULL OR r.rowid<(SELECT rowid FROM runs WHERE id=@cursor))
            ORDER BY r.rowid DESC LIMIT 5
            """,
            new { eventArg, item, id, layer, cursor });

    internal List<FindInitiatorRow> FindInitiator(string run) =>
        db.Query<FindInitiatorRow>(
            """
            SELECT event,run FROM brain_origins JOIN run_lineage ON ancestor=run WHERE
                child=@run
            """,
            new { run });

    internal long? ReadBeginCommand(string run, string digest) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM brain_origins b JOIN budget_waits w USING(event)
            JOIN run_lineage l ON l.ancestor=w.run JOIN local_calls c ON c.run=l.child
            WHERE b.run=@run AND c.command_digest=@digest AND c.done=1
            """,
            new { run, digest });

    internal object? ReadBudgetProgress(string eventId, string? runId) =>
        db.Scalar(
            """
            SELECT b.run FROM brain_origins b JOIN runs r ON r.id=b.run
            WHERE b.event=@eventId AND b.run IS NOT @runId AND (
                EXISTS(SELECT 1 FROM budget_waits w WHERE w.run=b.run)
                OR (r.state='completed' AND EXISTS(
                    SELECT 1 FROM operating_admissions o WHERE o.root=b.run)))
            ORDER BY EXISTS(SELECT 1 FROM local_calls WHERE run=b.run) DESC,
                r.rowid DESC LIMIT 1
            """,
            new { eventId, runId });

    internal int InsertAttachActivation(string run, string? eventArg) =>
        db.Execute(
            "INSERT INTO brain_origins(run, event) VALUES(@run,@eventArg)",
            new { run, eventArg });

    internal string? ReadAdmitOperating(string root) =>
        db.Scalar<string>(
            """
            SELECT coalesce('discovery:'||discovery_item,'event:'||event)
            FROM brain_origins WHERE run=@root
            """,
            new { root });

    internal string? GetDecisionByRun(string? runId) =>
        db.Scalar<string>("SELECT decision FROM brain_origins WHERE run=@runId", new { runId });

    internal long? ReadRejectBrainEvent(string id) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM brain_origins JOIN brain_inbox USING(run)
            WHERE brain_inbox.event=@id AND decision IS NOT NULL
            """,
            new { id });

    internal void DeleteCommitDisposition(string runId) =>
        db.Execute("UPDATE brain_origins SET decision=NULL WHERE run=@runId", new { runId });

    internal int InsertSaveDecision(string eventId, string? runId, string decision) =>
        db.Execute(
            """
            UPDATE brain_origins SET decision=@decision WHERE run=@runId AND decision IS NULL
            AND EXISTS(SELECT 1 FROM brain_inbox WHERE event=@eventId AND run=@runId
                AND state='running')
            """,
            new { eventId, runId, decision });
}
