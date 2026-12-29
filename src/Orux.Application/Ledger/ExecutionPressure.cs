using System.Text.Json;
using Orux.Core;

namespace Orux.Application.Ledger;

/// <summary>Provides effort history operations.</summary>
public sealed partial class EffortHistory
{
    internal void PinExecutionLimits(string run) =>
        writer.Execution.PinExecutionLimits(
                                run,
                                Limits.Calls,
                                Limits.Tools,
                                Limits.Activities);

    internal object ExecutionPressure(string run)
    {
        static object Gauge(int? limit, long used) => new
        {
            limit,
            used,
            remaining = limit == null ? (long?)null : Math.Max(0, limit.Value - used),
        };
        string root = writer.BudgetRoot(run);
        var pinned =
            writer.Execution.ExecutionPressureRuns(root)
                .Select(r => new { Calls = r.Calls, Tools = r.Tools, Activities = r.Activities })
                    .SingleOrDefault();
        return new
        {
            root,
            attempts = Gauge(pinned?.Calls, accounting.UsageForRun(root, true).Calls),
            tools = Gauge(pinned?.Tools, Calls.TreeToolAdmissions(root)),
            activities = Gauge(pinned?.Activities, Calls.TreeActivityCharges(root)),
            reason = writer.Execution.GetReasonByRun(run),
            failedActivity = writer.Execution.ReadExecutionPressure(run),
            refusal =
                writer.Execution.ExecutionPressureActivityOccurrences(run)
                    .Select(r => JsonSerializer.Deserialize<JsonElement?>(r)).SingleOrDefault(),
            lastFinish = writer.Usage.ReadExecutionPressure(run),
            lastProposal = writer.Usage.ExecutionPressure(run).Select(r => new
            {
                attempt = r.Id,
                activity = r.Block,
                names = JsonSerializer.Deserialize<string[]>(r.Tools),
                count = r.Count,
            }).SingleOrDefault(),
            lastAdmission = writer.Dispatch.ReadExecutionPressure(run),
        };
    }

    object IEffortHistoryProjection.ExecutionPressure(string run) =>
        ExecutionPressure(run);
}

internal sealed partial class LedgerAccounting : IAccountingProjection
{
    // A rejected tool call has no admission. Keep only recognised names, never arguments.
    internal void RecordProposals(string attempt, IReadOnlyList<PromptPart> response)
    {
        PromptPart[] calls = response
            .Where(p => p.Text == "Tool call" && p.Data.HasValue).ToArray();
        if (calls.Length == 0)
            return;
        string? version = writer.Usage.ReadRecordProposals(attempt);
        string[] bindings = version == null ? [] : catalog.DesignFor(version)?.Rows
            .SelectMany(r => r.Tools ?? []).Distinct().ToArray() ?? [];
        string[] names = calls.Take(32).Select(
            c => ProposalName(c.Data!.Value, bindings)).ToArray();
        writer.Usage.RecordProposals(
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
