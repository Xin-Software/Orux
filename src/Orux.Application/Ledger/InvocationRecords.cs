using Orux.Core;

namespace Orux.Application.Ledger;

internal sealed partial class LedgerExecutionRecords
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
