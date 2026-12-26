using System.Text.Json;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class ExecutionQueries
{
    /// <summary>Pages through recorded model calls for the run.</summary>
    public RecordPage<ModelInvocationRecord> ModelInvocations(
        string owner,
        string run,
        string? after = null,
        int limit = 50)
    {
        lock (writer.Sync)
        {
            long cursor = RecordCursor(owner, run, after, limit);
            List<ModelInvocationRecord> rows =
                writer.Usage.Attempts.ModelInvocations(run, cursor, limit + 1)
                    .Select(r => new ModelInvocationRecord(
                        r.Id,
                        r.Run,
                        r.Visit,
                        r.Block,
                        r.State,
                        r.Started,
                        r.Settled,
                        r.Provider,
                        r.Model,
                        r.InputCap,
                        r.OutputCap,
                        r.Input,
                        r.Output,
                        r.Cached,
                        r.Reasoning,
                        r.Duration,
                        r.Finish,
                        r.Availability ?? "unavailable",
                        r.OutputAvailability ?? "unavailable")
                    {
                        OutputLimitSource = r.Source,
                        PrefixComparison = r.Previous is null ? null : new PromptComparison(
                            r.Previous!,
                            r.Section,
                            r.Bytes),
                        PriceVersion = r.Price,
                        Sections = r.Report is null
                            ? null
                            : JsonSerializer.Deserialize<SectionReport>(
                                r.Report!),
                        CacheWrites = r.Total is null ? null : new CacheWrites(
                            r.Total.Value,
                            r.Brief,
                            r.Extended),
                    }).ToList();
            return new(rows.Take(limit).ToArray(), rows.Count > limit ? rows[limit - 1].Id : null);
        }
    }

    /// <summary>Pages through registered tool calls and child workflow calls.</summary>
    public RecordPage<ToolInvocationRecord> ToolInvocations(
        string owner,
        string run,
        string? after = null,
        int limit = 50)
    {
        lock (writer.Sync)
        {
            Runs.Get(owner, run);
            if (limit is < 1 or > 100 || after?.Length > 128)
                throw new ApiError(
                    422,
                    "invalid_record_page");
            string? start = after ==
                null ? null : writer.Dispatch.ToolApprovals
                    .ReadToolInvocations(run, after) as string
                ?? throw new ApiError(422, "invalid_record_cursor");
            List<ToolInvocationRecord> rows = writer.Dispatch.ToolApprovals.ToolInvocations(
                                run,
                                after,
                                start,
                                limit + 1).Select(r =>
                                    ReadToolInvocation(r) with
                                    {
                                        Process = r.Environment is null
                                    ? null
                                    : new(
                                        r.Environment!,
                                        r.Workspace,
                                        r.Access,
                                        (int?)r.ExitCode,
                                        r.Error),
                                    }).ToList();
            return new(rows.Take(limit).ToArray(), rows.Count > limit ? rows[limit - 1].Id : null);
        }
    }

    /// <summary>Returns the available evidence for one tool invocation.</summary>
    public ToolValueEvidence ToolEvidence(string owner, string run, string invocation)
    {
        lock (writer.Sync)
        {
            Runs.Get(owner, run);
            return writer.Dispatch.LocalCalls.ToolEvidence(run, invocation)
                .Select(r => new ToolValueEvidence(
                    invocation,
                    r.EvidenceAvailability,
                    r.Result is null ? null : JsonSerializer.Deserialize<JsonElement>(
                        r.Result!))).SingleOrDefault() ?? throw new ApiError(
                            404,
                            "unknown_tool_invocation");
        }
    }

    // Table and key are compile-time call-site constants, never request values.
    private long RecordCursor(
        string owner,
        string run,
        string? after,
        int limit)
    {
        Runs.Get(owner, run);
        if (limit is < 1 or > 100 || after?.Length > 128)
            throw new ApiError(
                422,
                "invalid_record_page");
        return after == null ? 0 : Convert.ToInt64(
            writer.Usage.Attempts.ReadRecordCursor(run, after)
            ?? throw new ApiError(422, "invalid_record_cursor"));
    }
    private static ToolInvocationRecord ReadToolInvocation(ToolApprovalsMap.ToolInvocationRow row)
    {
        bool intent = row.Intent;
        bool done = row.Done;
        bool approved = row.Approved;
        bool interrupted = row.RunState is "uncertain" or "interrupted";
        bool pending = interrupted && !done && (intent || approved);
        return new(
            row.Id,
            row.Run,
            row.Visit,
            row.Tool,
            row.Status,
            row.Started,
            row.Settled,
            intent,
            done || row.Settled is not null && !intent && !approved,
            row.Status == "uncertain" || pending,
            approved,
            row.EvidenceAvailability,
            row.Kind,
            row.Child,
            row.CallKey,
            row.ModelAttempt);
    }
}
