using Orux.Core;

namespace Orux.Application.Records;

internal sealed partial class ExecutionRecords
{
    /// <summary>Gets the current record revision and state for a run owned by the caller.</summary>
    public ExecutionRecordChange RecordChange(string owner, string run) =>
        queries.Get<RecordChangeQuery, ExecutionRecordChange>(
            new RecordChangeQuery(owner, run)).Require();

    /// <summary>Gets the execution record for a run owned by the caller.</summary>
    public ExecutionRecord Execution(string owner, string id) =>
        queries.Get<ExecutionQuery, ExecutionRecord>(
            new ExecutionQuery(owner, id)).Require();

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
        queries.Get<ExecutionsQuery, RecordPage<ExecutionRecord>>(
            new ExecutionsQuery(owner, after, limit, workflow, status)).Require();

    ValueEvidence IExecutionRecords.EvidenceValue(
        string owner,
        string run,
        string occurrence,
        string direction,
        string port) => queries.Get<EvidenceValueQuery, ValueEvidence>(
            new(owner, run, occurrence, direction, port)).Require();

    RecordPage<Invocation> IExecutionRecords.ChildInvocations(
        string owner,
        string parent,
        string? after,
        int limit) => queries.Get<ChildInvocationsQuery, RecordPage<Invocation>>(
            new(owner, parent, after, limit)).Require();
}
