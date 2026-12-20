using System.Text.Json;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    internal bool DiscoveryBudgetAvailable(int limit)
    {
        lock (writer.Sync)
            return limit < 0 || accounting.RecentDiscoveryRequests() < limit;
    }

    internal object BrainResources(JsonElement request)
    {
        Fields.Object(request, "eventId", "itemId", "runId", "layer", "cursor");
        string? layer = Fields.Text(request, "layer", 16);
        if (layer is not (null or "discovery" or "foreground"))
            throw new ApiError(422, "invalid_layer");
        lock (writer.Sync)
        {
            var rows = writer.Rows(
                """
                WITH origins AS (
                    SELECT o.run,o.event,NULL item,'foreground' layer FROM brain_origins o
                    WHERE NOT EXISTS(SELECT 1 FROM discovery_runs d WHERE d.run=o.run)
                    UNION ALL
                    SELECT d.run,q.origin,d.item,'discovery'
                    FROM discovery_runs d JOIN discovery_items q ON q.id=d.item
                )
                SELECT r.id,r.workflow,r.version,r.state,r.created,r.updated,e.environment,
                    e.revision,i.parent,o.run,o.event,o.item,o.layer
                FROM origins o JOIN run_lineage l ON l.ancestor=o.run
                JOIN runs r ON r.id=l.child
                LEFT JOIN invocations i ON i.child=r.id
                LEFT JOIN session_environments e ON e.session=r.session
                WHERE ($0 IS NULL OR o.event=$0 OR EXISTS(
                    SELECT 1 FROM discovery_members WHERE event=$0 AND item=o.item))
                    AND ($1 IS NULL OR o.item=$1)
                    AND ($2 IS NULL OR r.id=$2) AND ($3 IS NULL OR o.layer=$3)
                    AND ($4 IS NULL OR r.rowid<(SELECT rowid FROM runs WHERE id=$4))
                ORDER BY r.rowid DESC LIMIT 5
                """,
                r => new
                {
                    runId = r.GetString(0),
                    workflow = r.GetString(1),
                    version = r.GetString(2),
                    state = r.GetString(3),
                    created = r.GetString(4),
                    updated = r.GetString(5),
                    environment = Text(r, 6),
                    environmentRevision = Text(r, 7),
                    parent = Text(r, 8),
                    root = r.GetString(9),
                    eventId = r.GetString(10),
                    itemId = Text(r, 11),
                    layer = r.GetString(12),
                },
                Fields.Text(request, "eventId", 512),
                Fields.Text(request, "itemId", 128),
                Fields.Text(request, "runId", 128),
                layer,
                Fields.Text(request, "cursor", 128)
            );
            return new
            {
                agent = RequireBrain().Settings.Identity,
                weekly = WeeklyUsage(),
                hourlyRequests = accounting.RecentDiscoveryRequests(),
                items = rows.Take(4).Select(
                    execution => new { execution, usage = DirectUsage(execution.runId) }
                ).ToArray(),
                cursor = rows.Count > 4 ? rows[3].runId : null,
            };
        }
    }

    private object DirectUsage(string run)
    {
        RecordPage<ModelInvocationRecord> page = ModelInvocations("local", run, limit: 64);
        var recalls = writer.Rows(
            """
            SELECT r.id,r.visit,r.sources,
                (SELECT json_group_array(attempt) FROM recall_deliveries WHERE receipt=r.id),
                (SELECT json_group_array(attempt) FROM recall_ambiguities WHERE receipt=r.id)
            FROM recall_receipts r WHERE r.run=$0 ORDER BY r.id
            """,
            r => new
            {
                id = r.GetInt64(0),
                visit = r.GetString(1),
                sources = JsonSerializer.Deserialize<BrainEvidence[]>(r.GetString(2)),
                requests = JsonSerializer.Deserialize<string[]>(r.GetString(3)),
                ambiguousRequests = JsonSerializer.Deserialize<string[]>(r.GetString(4)),
            },
            run
        );
        return new
        {
            totals = accounting.UsageForRun(run, false),
            attempts = page.Items,
            attemptCursor = page.NextCursor,
            pressure = ExecutionPressure(run),
            toolCalls = writer.Scalar(
                """
                SELECT (SELECT count(*) FROM local_calls WHERE run=$0) +
                    (SELECT count(*) FROM invocations WHERE parent=$0 AND tool=1)
                """,
                run
            ),
            recalls,
            cost = (decimal?)null,
            currency = (string?)null,
        };
    }
}

internal sealed partial class SqliteAccounting
{
    // Count reservations including interrupted calls. A replayed settlement never adds a charge.
    internal long RecentDiscoveryRequests() => (long)writer.Scalar(
        """
        SELECT count(*) FROM attempts a
        LEFT JOIN invocations i ON i.child=a.run
        JOIN discovery_runs d ON d.run=coalesce(i.root,a.run)
        WHERE a.started>$0
        """,
        DateTimeOffset.UtcNow.AddHours(-1).ToString("O")
    )!;

    private void CheckDiscoveryBudget(string root)
    {
        if (writer.Scalar(
            """
            SELECT hourly FROM discovery_config
            WHERE EXISTS(SELECT 1 FROM discovery_runs WHERE run=$0)
            """,
            root
        ) is long limit and >= 0 && RecentDiscoveryRequests() >= limit)
            throw new InvalidOperationException("discovery_request_limit");
    }
}
