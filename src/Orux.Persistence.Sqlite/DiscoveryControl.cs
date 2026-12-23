using System.Text.Json;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    private BrainRevision? DiscoveryRevision() =>
        writer.Scalar("SELECT revision FROM discovery_config") is string json
            ? JsonSerializer.Deserialize<BrainRevision>(json) : null;

    internal object DiscoveryStatus(long offset = 0)
    {
        lock (writer.Sync)
        {
            if (DiscoveryRevision() is not { } active)
                return new { configured = false };
            int hourly = Convert.ToInt32(writer.Scalar("SELECT hourly FROM discovery_config"));
            return new
            {
                configured = true,
                intake = writer.Scalar("SELECT intake FROM discovery_config"),
                active.Workflow,
                active.Version,
                paused = writer.Scalar("SELECT paused FROM discovery_config") is 1L,
                hourly = hourly < 0 ? (int?)null : hourly,
                budgetAvailable = DiscoveryBudgetAvailable(hourly) && WeeklyAvailable(),
                overflow = writer.Scalar("SELECT overflow FROM discovery_config"),
                items = writer.Rows(
                    """
                    SELECT id,origin,reason,subject,reference,revision,parent,state,
                        attempts,run,detail,created,due,step,failures,
                        json_extract(interest,'$.priority'),json_extract(interest,'$.opportunity'),
                        json_extract(interest,'$.decision')
                    FROM discovery_items
                    ORDER BY state NOT IN ('done','expired','discarded') DESC,
                        rowid DESC LIMIT 32 OFFSET $0
                    """,
                    r => new
                    {
                        id = r.GetString(0),
                        origin = r.GetString(1),
                        reason = r.GetString(2),
                        subject = Text(r, 3),
                        reference = Text(r, 4),
                        revision = r.GetInt64(5),
                        parent = Text(r, 6),
                        state = r.GetString(7),
                        attempts = r.GetInt32(8),
                        runId = Text(r, 9),
                        detail = Text(r, 10),
                        created = r.GetInt64(11),
                        due = r.GetInt64(12),
                        continuation = r.GetInt32(13),
                        failures = r.GetInt32(14),
                        priority = Text(r, 15),
                        opportunity = Text(r, 16),
                        decision = Text(r, 17),
                    },
                    Math.Max(0, offset)
                ),
            };
        }
    }

    internal object InstallDiscovery(
        string workflow,
        string version,
        long hourly,
        string? intake = null
    )
    {
        if (intake is not (null or "agent" or "automatic"))
            throw new ApiError(422, "invalid_intake");
        if (hourly is < -1 or > 1000)
            throw new ApiError(422, "invalid_discovery_budget");
        writer.Write(() => SaveDiscovery(workflow, version, hourly, intake, paused: true));
        discoveryReady.TrySetResult();
        return DiscoveryStatus();
    }

    private int SaveDiscovery(
        string workflow,
        string version,
        long hourly,
        string? intake,
        bool paused
    )
    {
        RequireBrain();
        if (Catalog.DesignFor(version) is not { } graph || graph.Id != workflow
            || !DiscoveryAllowed(graph, []))
            throw new ApiError(422, "unsafe_discovery_workflow");
        BrainRevision revision = DiscoveryRevision() is { } prior
            && prior.Version == version
            ? prior : PinBrain(workflow, version, "none");
        return writer.Exec(
            """
            INSERT INTO discovery_config(singleton,revision,paused,hourly,intake)
            VALUES(1,$0,$3,$1,coalesce($2,'automatic'))
            ON CONFLICT(singleton) DO UPDATE SET
                revision=excluded.revision,paused=excluded.paused,hourly=excluded.hourly,
                intake=coalesce($2,discovery_config.intake)
            """,
            JsonSerializer.Serialize(revision),
            hourly == -1 ? writer.Scalar("SELECT hourly FROM discovery_config") ?? 24
                : hourly,
            intake,
            paused ? 1 : 0
        );
    }

    private static readonly HashSet<string> DiscoveryMethods =
    [
        "settle", "discovery", "investigate", "retrieve", "retrieveGraph", "remember",
        "encode", "define", "compare",
        "discoveryGraph", "relate", "reviewLink",
        "history", "budget", "progress", "interest", "signal", "explore", "research",
    ];

    private static readonly HashSet<string> DiscoveryActivities =
    [
        "Route experiment", "Validate settlement",
        "Custom Inference",
        "Create Context", "Custom Agent", "Append Context", "Select Context",
        "Workflow Input", "Managed Agent", "Managed Inference", "Call workflow", "Return",
        "Branch", "Transform",
    ];

    internal static bool DiscoveryMethod(string method) => DiscoveryMethods.Contains(method);

    private bool DiscoveryAllowed(WorkflowDesign graph, HashSet<string> seen) =>
        graph.Rows.All(
            row => DiscoveryActivity(row) && Bindings(row).All(key => DiscoveryCall(key, seen))
        );

    private bool DiscoveryCall(string key, HashSet<string> seen)
    {
        if (!Catalog.TryCallable(key, out CallableWorkflow? target))
            return false;
        return !seen.Add(target.Version) || Catalog.DesignFor(target.Version) is { } child
            && DiscoveryAllowed(child, seen);
    }

    private static bool DiscoveryActivity(WorkflowRow row)
    {
        if (row.BrainShell || row.ChildSessions?.Count > 0 || row.FromFile)
            return false;
        if (row.Kind == "Agent records")
            return row.Configuration?.TryGetValue("method", out JsonElement method) == true
                && method.GetString() is string name && DiscoveryMethod(name);
        return DiscoveryActivities.Contains(row.Kind);
    }

    private void ReleaseDiscovery(string id)
    {
        if (writer.Scalar(
            "SELECT run FROM discovery_items WHERE id=$0 AND state='uncertain'",
            id
        ) is not string run)
            return;
        if (Get("local", run).SessionId is string session && BlockingRun("local", session) == run)
            ReleaseBlocker("local", session, run);
    }

    private int ConfigureDiscovery(string action, long hourly) => action switch
    {
        "agent" or "automatic" => writer.Exec("UPDATE discovery_config SET intake=$0", action),
        "pause" or "resume" => writer.Exec(
            "UPDATE discovery_config SET paused=$0",
            action == "pause" ? 1 : 0
        ),
        "unthrottle" => writer.Exec("UPDATE discovery_config SET hourly=-1"),
        "budget" when hourly is >= 0 and <= 1000 => writer.Exec(
            "UPDATE discovery_config SET hourly=$0",
            hourly
        ),
        _ => throw new ApiError(422, "invalid_discovery_action"),
    };

    internal object ControlDiscovery(string action, string? id, long hourly)
    {
        writer.Write(
            () =>
            {
                if (DiscoveryRevision() == null)
                    throw new ApiError(409, "discovery_not_installed");
                if (action == "discard" && id != null)
                    ReleaseDiscovery(id);
                int changed = action switch
                {
                    "discard" => writer.Exec(
                        """
                        UPDATE discovery_items SET state='discarded',interest=NULL
                        WHERE id=$0 AND state IN ('pending','backlog','failed','uncertain')
                        """,
                        id
                    ),
                    "retry" => writer.Exec(
                        """
                        UPDATE discovery_items SET state='pending',due=unixepoch(),failures=0
                        WHERE id=$0 AND state='failed'
                        AND NOT EXISTS(SELECT 1 FROM discovery_signals WHERE item=$0)
                        AND NOT EXISTS(SELECT 1 FROM relationship_changes WHERE item=$0)
                        AND NOT EXISTS(SELECT 1 FROM discovery_items WHERE parent=$0)
                        AND NOT EXISTS (
                            SELECT 1 FROM learning_receipts l JOIN brain_origins o
                            ON o.event=l.activation WHERE o.run=discovery_items.run)
                        """,
                        id
                    ),
                    _ => ConfigureDiscovery(action, hourly),
                };
                if (changed == 0)
                    throw new ApiError(409, "discovery_conflict");
                writer.AfterCommit(Wake);
                return changed;
            }
        );
        return DiscoveryStatus();
    }
}
