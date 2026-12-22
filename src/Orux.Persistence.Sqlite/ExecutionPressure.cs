using System.Text.Json;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    private void PinExecutionLimits(string run) => writer.Exec(
        "INSERT INTO brain_limits VALUES($0,$1,$2,$3)",
        run,
        Limits.Calls,
        Limits.Tools,
        Limits.Activities
    );

    private object ExecutionPressure(string run)
    {
        static object Gauge(int? limit, long used) => new
        {
            limit,
            used,
            remaining = limit == null ? (long?)null : Math.Max(0, limit.Value - used),
        };
        string root = writer.BudgetRoot(run);
        var pinned = writer.Rows(
            "SELECT calls,tools,activities FROM brain_limits WHERE run=$0",
            r => new { Calls = r.GetInt32(0), Tools = r.GetInt32(1), Activities = r.GetInt32(2) },
            root
        ).SingleOrDefault();
        return new
        {
            root,
            attempts = Gauge(pinned?.Calls, accounting.UsageForRun(root, true).Calls),
            tools = Gauge(pinned?.Tools, TreeToolAdmissions(root)),
            activities = Gauge(pinned?.Activities, TreeActivityCharges(root)),
            reason = writer.Scalar("SELECT reason FROM reasons WHERE run=$0", run),
            failedActivity = writer.Scalar(
                """
                SELECT block FROM activity_occurrences
                WHERE run=$0 AND (status='faulted'
                    OR (result_case='failure' AND behavior='produced')
                    OR json_extract(provenance,'$.refusal') IS NOT NULL)
                ORDER BY rowid DESC LIMIT 1
                """,
                run
            ),
            refusal = writer.Rows(
                """
                SELECT json_extract(provenance,'$.refusal') FROM activity_occurrences
                WHERE run=$0 AND json_extract(provenance,'$.refusal') IS NOT NULL
                ORDER BY rowid DESC LIMIT 1
                """,
                r => JsonSerializer.Deserialize<JsonElement?>(r.GetString(0)),
                run
            ).SingleOrDefault(),
            lastFinish = writer.Scalar(
                "SELECT finish FROM attempts WHERE run=$0 ORDER BY rowid DESC LIMIT 1",
                run
            ),
            lastProposal = writer.Rows(
                """
                SELECT a.id,a.block,p.tools,p.count FROM attempts a
                JOIN action_proposals p ON p.attempt=a.id
                WHERE a.run=$0 ORDER BY a.rowid DESC LIMIT 1
                """,
                r => new
                {
                    attempt = r.GetString(0),
                    activity = Text(r, 1),
                    names = JsonSerializer.Deserialize<string[]>(r.GetString(2)),
                    count = r.GetInt32(3),
                },
                run
            ).SingleOrDefault(),
            lastAdmission = writer.Scalar(
                """
                SELECT action FROM (
                    SELECT tool action,started FROM local_calls WHERE run=$0
                    UNION ALL SELECT r.workflow,r.created FROM invocations i
                    JOIN runs r ON r.id=i.child WHERE i.parent=$0 AND i.tool=1
                ) ORDER BY started DESC LIMIT 1
                """,
                run
            ),
        };
    }
}

internal sealed partial class SqliteAccounting
{
    // A rejected tool call has no admission. Keep only recognised names, never arguments.
    private void RecordProposals(string attempt, IReadOnlyList<PromptPart> response)
    {
        PromptPart[] calls = response
            .Where(p => p.Text == "Tool call" && p.Data.HasValue).ToArray();
        if (calls.Length == 0)
            return;
        string? version = writer.Scalar(
            "SELECT r.version FROM attempts a JOIN runs r ON r.id=a.run WHERE a.id=$0",
            attempt
        ) as string;
        string[] bindings = version == null ? [] : catalog.DesignFor(version)?.Rows
            .SelectMany(r => r.Tools ?? []).Distinct().ToArray() ?? [];
        string[] names = calls.Take(32).Select(
            c => ProposalName(c.Data!.Value, bindings)
        ).ToArray();
        writer.Exec(
            "INSERT OR IGNORE INTO action_proposals VALUES($0,$1,$2)",
            attempt,
            JsonSerializer.Serialize(names),
            calls.Length
        );
    }

    private string ProposalName(JsonElement data, string[] bindings)
    {
        if (data.ValueKind != JsonValueKind.Object
            || !data.TryGetProperty("Name", out JsonElement property)
            || property.ValueKind != JsonValueKind.String)
            return "unknown";
        string name = property.GetString()!;
        string prefix = "workflow:" + name + "@";
        if (name == BuiltInTools.Shell || catalog.ToolResource(name) != null
            || bindings.Any(b => b.StartsWith(prefix, StringComparison.Ordinal)))
            return catalog.Secrets.Redact(name);
        return "unknown";
    }
}
