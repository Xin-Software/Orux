using static Orux.Persistence.Sqlite.SqliteExecutionRecords;
using Orux.Application;
using System.Text.Json;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class SqliteExecutionRecords
{
    /// <summary>Pages through recorded model calls for the run.</summary>
    public RecordPage<ModelInvocationRecord> ModelInvocations(
        string owner,
        string run,
        string? after = null,
        int limit = 50) =>
        writer.Queries.Get<ModelInvocationsQuery, RecordPage<ModelInvocationRecord>>(
            new ModelInvocationsQuery(owner, run, after, limit)).Value;

    /// <summary>Pages through registered tool calls and child workflow calls.</summary>
    public RecordPage<ToolInvocationRecord> ToolInvocations(
        string owner,
        string run,
        string? after = null,
        int limit = 50) =>
        writer.Queries.Get<ToolInvocationsQuery, RecordPage<ToolInvocationRecord>>(
            new ToolInvocationsQuery(owner, run, after, limit)).Value;

    /// <summary>Returns the available evidence for one tool invocation.</summary>
    public ToolValueEvidence ToolEvidence(string owner, string run, string invocation) =>
        writer.Queries.Get<ToolEvidenceQuery, ToolValueEvidence>(
            new ToolEvidenceQuery(owner, run, invocation)).Value;

    // Table and key are compile-time call-site constants, never request values.
    internal long RecordCursor(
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
    internal static ToolInvocationRecord ReadToolInvocation(ToolApprovalsMap.ToolInvocationRow row)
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

internal sealed record ModelInvocationsQuery(
    string Owner,
    string Run,
    string? After,
    int Limit)
    : IQuery<RecordPage<ModelInvocationRecord>>;

internal sealed class ModelInvocationsHandler(
    SqliteWriteContext writer,
    SqliteExecutionRecords ledger)
    : QueryHandler<ModelInvocationsQuery, RecordPage<ModelInvocationRecord>>
{
    /// <inheritdoc />
    protected override RecordPage<ModelInvocationRecord> Execute(ModelInvocationsQuery message)
    {
        int limit = message.Limit;
        lock (writer.Sync)
        {
            long cursor = ledger.RecordCursor(message.Owner, message.Run, message.After, limit);
            List<ModelInvocationRecord> rows =
                writer.Usage.Attempts.ModelInvocations(message.Run, cursor, limit + 1)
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
}

internal sealed record ToolInvocationsQuery(
    string Owner,
    string Run,
    string? After,
    int Limit)
    : IQuery<RecordPage<ToolInvocationRecord>>;

internal sealed class ToolInvocationsHandler(
    SqliteWriteContext writer,
    SqliteExecutionRecords ledger)
    : QueryHandler<ToolInvocationsQuery, RecordPage<ToolInvocationRecord>>
{
    /// <inheritdoc />
    protected override RecordPage<ToolInvocationRecord> Execute(ToolInvocationsQuery message)
    {
        string run = message.Run;
        string? after = message.After;
        int limit = message.Limit;
        lock (writer.Sync)
        {
            ledger.Runs.Get(message.Owner, run);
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
}

internal sealed record ToolEvidenceQuery(
    string Owner,
    string Run,
    string Invocation)
    : IQuery<ToolValueEvidence>;

internal sealed class ToolEvidenceHandler(
    SqliteWriteContext writer,
    SqliteExecutionRecords ledger)
    : QueryHandler<ToolEvidenceQuery, ToolValueEvidence>
{
    /// <inheritdoc />
    protected override ToolValueEvidence Execute(ToolEvidenceQuery message)
    {
        lock (writer.Sync)
        {
            ledger.Runs.Get(message.Owner, message.Run);
            return writer.Dispatch.LocalCalls.ToolEvidence(message.Run, message.Invocation)
                .Select(r => new ToolValueEvidence(
                    message.Invocation,
                    r.EvidenceAvailability,
                    r.Result is null ? null : JsonSerializer.Deserialize<JsonElement>(
                        r.Result!))).SingleOrDefault() ?? throw new ApiError(
                            404,
                            "unknown_tool_invocation");
        }
    }
}
