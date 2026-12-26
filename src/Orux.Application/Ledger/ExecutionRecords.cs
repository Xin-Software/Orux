using Orux.Core;

namespace Orux.Application.Ledger;

internal sealed partial class LedgerExecutionRecords
{
    /// <summary>Gets the current record revision and state for a run owned by the caller.</summary>
    public ExecutionRecordChange RecordChange(string owner, string run) =>
        writer.Queries.Get<RecordChangeQuery, ExecutionRecordChange>(
            new RecordChangeQuery(owner, run)).Value;

    /// <summary>Gets the execution record for a run owned by the caller.</summary>
    public ExecutionRecord Execution(string owner, string id) =>
        writer.Queries.Get<ExecutionQuery, ExecutionRecord>(
            new ExecutionQuery(owner, id)).Value;

    // Size the page before reading the results. One historical result must
    // remain retrievable even after the administrator reduces the admission policy.
    internal static int ResultPageSize(IEnumerable<long> sizes, int limit)
    {
        long bytes = 0;
        int count = 0;
        foreach (long size in sizes.Take(limit))
        {
            bytes += size;
            if (count > 0 && bytes > Capacity.Current.EnvelopeBytes)
                break;
            count++;
        }
        return count;
    }

    /// <summary>Lists an owner's execution records in descending run order.</summary>
    public RecordPage<ExecutionRecord> Executions(
        string owner,
        string? after = null,
        int limit = 50,
        string? workflow = null,
        string? status = null) =>
        writer.Queries.Get<ExecutionsQuery, RecordPage<ExecutionRecord>>(
            new ExecutionsQuery(owner, after, limit, workflow, status)).Value;

    internal RecordPage<ExecutionRecord> ReadExecutions(
        string owner,
        string? after = null,
        int limit = 50,
        string? workflow = null,
        string? status = null)
    {
        if (limit is < 1 or > 100
            || after?.Length > 128 || workflow?.Length > 128 || status?.Length > 32)
            throw new ApiError(422, "invalid_record_page");
        lock (writer.Sync)
        {
            long cursor = after == null
                ? long.MaxValue
                : Convert.ToInt64(
                    writer.Execution.Runs.ReadExecutions(owner, after)
                        ?? throw new ApiError(422, "invalid_record_cursor"));
            List<(string Id, long Bytes)> ids = writer.Execution.Runs.Executions(
                                owner,
                                cursor,
                                workflow,
                                status,
                                limit + 1).Select(r => (Id: r.Id, Bytes: r.Size)).ToList();
            int count = ResultPageSize(ids.Select(item => item.Bytes), limit);
            return new(
                ids.Take(count).Select(item => Execution(owner, item.Id)).ToArray(),
                ids.Count > count ? ids[count - 1].Id : null);
        }
    }

    ValueEvidence IExecutionRecords.EvidenceValue(
        string owner,
        string run,
        string occurrence,
        string direction,
        string port) => Blocks.EvidenceValue(owner, run, occurrence, direction, port);

    RecordPage<Invocation> IExecutionRecords.ChildInvocations(
        string owner,
        string parent,
        string? after,
        int limit) => Calls.ChildInvocations(owner, parent, after, limit);
}
