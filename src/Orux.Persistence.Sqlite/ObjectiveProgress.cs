using System.Text.Json;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    // Only the active coordinator receives live totals. Never inherit them in child agents.
    string? IBrainGuidance.EffortFor(string run)
    {
        lock (writer.Sync)
        {
            if (writer.Scalar(
                """
                SELECT event FROM brain_inbox WHERE run=$0 AND state IN ('running','discovering')
                """,
                run
            ) is not string id || !(IsOperatorEvent(id) || IsDiscovery(id)))
                return null;
            Usage usage = accounting.UsageForRun(run, true);
            if (usage.Calls == 0)
                return null;
            return $"Activation effort so far: requests={usage.Calls}, "
                + $"{usage.ReportedInput} input tokens, {usage.ReportedOutput} output tokens, "
                + $"{usage.Unsettled} unsettled requests.";
        }
    }

    // The authenticated activation fixes the scope. Never accept another run from the model.
    internal object ObjectiveProgress(BrainReceipt item)
    {
        lock (writer.Sync)
        {
            string run = item.RunId!;
            bool discovery = IsDiscovery(item.EventId);
            return new
            {
                item.EventId,
                runId = run,
                layer = discovery ? "discovery" : "foreground",
                objective = CurrentObjective(item, discovery),
                elapsedSeconds = writer.Scalar(
                    "SELECT max(0,unixepoch()-unixepoch(created)) FROM runs WHERE id=$0",
                    run
                ),
                environment = writer.Scalar(
                    """
                    SELECT substr(environment,2) FROM session_environments e
                    JOIN runs r ON e.session=r.session WHERE r.id=$0
                    """,
                    run
                ) ?? "none",
                context = writer.Rows(
                    """
                    SELECT json_extract(provenance,'$.modelWindow')
                    FROM activity_occurrences WHERE run=$0
                    AND json_extract(provenance,'$.modelWindow') IS NOT NULL
                    ORDER BY rowid DESC LIMIT 1
                    """,
                    r => JsonSerializer.Deserialize<JsonElement?>(r.GetString(0)),
                    run
                ).SingleOrDefault(),
                usage = accounting.UsageForRun(run, true),
                cumulative = CumulativeProgress(item, discovery),
                procedureEffort = ProcedureEffort(item),
                recentInvestigations = discovery ? InvestigationCosts() : null,
                limits = ExecutionPressure(run),
                commands = RecentCommands(run),
                children = writer.Rows(
                    """
                    SELECT r.id,r.workflow,r.state FROM invocations i
                    JOIN runs r ON r.id=i.child WHERE i.parent=$0
                    ORDER BY r.created DESC LIMIT 8
                    """,
                    r => new
                    {
                        runId = r.GetString(0),
                        workflow = r.GetString(1),
                        state = r.GetString(2),
                    },
                    run
                ),
            };
        }
    }

    // The two indexes bind continuations to an event or item, independent of session reuse.
    private object CumulativeProgress(BrainReceipt item, bool discovery) => writer.Rows(
        """
        WITH RECURSIVE roots AS (
            SELECT run FROM discovery_runs WHERE $0 AND item=$1
            UNION ALL SELECT run FROM brain_origins WHERE NOT $0 AND event=$1
        ), included AS (
            SELECT run FROM roots UNION
            SELECT child FROM invocations JOIN included ON parent=included.run
        )
        SELECT (SELECT count(*) FROM roots),count(*),coalesce(sum(input),0),
            coalesce(sum(output),0),count(*) FILTER (WHERE state!='settled'),
            (SELECT count(*) FROM local_calls WHERE tool='shell' AND run IN included),
            (SELECT count(*) FROM local_calls c JOIN process_results p ON p.call=c.id
                WHERE c.tool='shell' AND c.run IN included AND p.exit_code!=0)
        FROM attempts WHERE run IN included
        """,
        r => new
        {
            activations = r.GetInt64(0),
            requests = r.GetInt64(1),
            inputTokens = r.GetInt64(2),
            outputTokens = r.GetInt64(3),
            unsettled = r.GetInt64(4),
            commands = r.GetInt64(5),
            nonzeroExits = r.GetInt64(6),
        },
        discovery,
        discovery ? item.Text : item.EventId
    ).Single();

    private object RecentCommands(string run) => writer.Rows(
        """
        SELECT c.id,c.status,p.exit_code,c.started,c.settled
        FROM local_calls c LEFT JOIN process_results p ON p.call=c.id
        WHERE c.run=$0 AND c.tool='shell' ORDER BY c.rowid DESC LIMIT 8
        """,
        r => new
        {
            callId = r.GetString(0),
            status = r.GetString(1),
            exitCode = r.IsDBNull(2) ? (int?)null : r.GetInt32(2),
            started = r.GetString(3),
            settled = Text(r, 4),
        },
        run
    );

    private object? CurrentObjective(BrainReceipt item, bool discovery) =>
        discovery
            ? writer.Scalar(
                """
                SELECT coalesce(substr(json_extract(interest,'$.topic'),1,256),subject,reason)
                FROM discovery_items WHERE run=$0
                """,
                item.RunId
            )
            : writer.Scalar("SELECT objective FROM focus_pins WHERE event=$0", item.EventId);

    internal object ResourcePressure()
    {
        lock (writer.Sync)
            return new
            {
                scope = "installation",
                commitments = writer.Scalar("SELECT count(*) FROM pending_obligations"),
                nextReview = writer.Scalar(
                    "SELECT min(json_extract(proposal,'$.reviewAt')) FROM pending_obligations"
                ),
                inbox = writer.Scalar(
                    "SELECT count(*) FROM brain_inbox WHERE state IN ('queued','deferred')"
                ),
                waitingOperators = writer.Scalar(
                    "SELECT count(*) FROM brain_inbox WHERE state='queued' AND instr(event,' ')=0"
                ),
                discovery = writer.Scalar(
                    "SELECT count(*) FROM discovery_items WHERE state IN ('pending','backlog')"
                ),
                storage = new
                {
                    source = "SQLite",
                    allocatedPages = writer.Scalar("PRAGMA page_count"),
                    reusablePages = writer.Scalar("PRAGMA freelist_count"),
                    pageBytes = writer.Scalar("PRAGMA page_size"),
                    maximumPages = writer.Scalar("PRAGMA max_page_count"),
                },
            };
    }
}
