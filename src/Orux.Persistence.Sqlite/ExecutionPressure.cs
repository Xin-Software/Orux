using System.Text.Json;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    private void PinExecutionLimits(string run) =>
        writer.Usage.BrainLimits.InsertPinExecutionLimits(
                                run,
                                Limits.Calls,
                                Limits.Tools,
                                Limits.Activities);

    private object ExecutionPressure(string run)
    {
        static object Gauge(int? limit, long used) => new
        {
            limit,
            used,
            remaining = limit == null ? (long?)null : Math.Max(0, limit.Value - used),
        };
        string root = writer.BudgetRoot(run);
        var pinned =
            writer.Usage.BrainLimits.ExecutionPressure(root)
                .Select(r => new { Calls = r.Calls, Tools = r.Tools, Activities = r.Activities })
                    .SingleOrDefault();
        return new
        {
            root,
            attempts = Gauge(pinned?.Calls, accounting.UsageForRun(root, true).Calls),
            tools = Gauge(pinned?.Tools, TreeToolAdmissions(root)),
            activities = Gauge(pinned?.Activities, TreeActivityCharges(root)),
            reason = writer.Execution.Reasons.GetReasonByRun(run),
            failedActivity = writer.Execution.ActivityOccurrences.ReadExecutionPressure(run),
            refusal =
                writer.Execution.ActivityOccurrences.ExecutionPressure(run)
                    .Select(r => JsonSerializer.Deserialize<JsonElement?>(r)).SingleOrDefault(),
            lastFinish = writer.Usage.Attempts.ReadExecutionPressure(run),
            lastProposal = writer.Usage.Attempts.ExecutionPressure(run).Select(r => new
            {
                attempt = r.Id,
                activity = r.Block,
                names = JsonSerializer.Deserialize<string[]>(r.Tools),
                count = r.Count,
            }).SingleOrDefault(),
            lastAdmission = writer.Dispatch.LocalCalls.ReadExecutionPressure(run),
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
        string? version = writer.Usage.Attempts.ReadRecordProposals(attempt) as string;
        string[] bindings = version == null ? [] : catalog.DesignFor(version)?.Rows
            .SelectMany(r => r.Tools ?? []).Distinct().ToArray() ?? [];
        string[] names = calls.Take(32).Select(
            c => ProposalName(c.Data!.Value, bindings)).ToArray();
        writer.Usage.ActionProposals.InsertRecordProposals(
            attempt,
            JsonSerializer.Serialize(names),
            calls.Length);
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
