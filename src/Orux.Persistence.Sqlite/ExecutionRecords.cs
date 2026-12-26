using Orux.Application;
using System.Text.Json;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class SqliteExecutionRecords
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

internal sealed record RecordChangeQuery(string Owner, string Run)
    : IQuery<ExecutionRecordChange>;

internal sealed class RecordChangeHandler(SqliteWriteContext writer)
    : QueryHandler<RecordChangeQuery, ExecutionRecordChange>
{
    /// <inheritdoc />
    protected override ExecutionRecordChange Execute(RecordChangeQuery message)
    {
        lock (writer.Sync)
        {
            return writer.Execution.Runs.RecordChange(message.Run, message.Owner)
                .Select(r => new ExecutionRecordChange(message.Run, r.RecordRevision, r.State))
                    .SingleOrDefault()
                ?? throw new ApiError(404, "unknown_run");
        }
    }
}

internal sealed record ExecutionQuery(string Owner, string Id)
    : IQuery<ExecutionRecord>;

internal sealed class ExecutionHandler(
    SqliteWriteContext writer,
    SqliteBlockState Blocks,
    SqliteAccounting accounting,
    SqliteExecutionRecords ledger)
    : QueryHandler<ExecutionQuery, ExecutionRecord>
{
    /// <inheritdoc />
    protected override ExecutionRecord Execute(ExecutionQuery message)
    {
        string id = message.Id;
        lock (writer.Sync)
        {
            Run run = ledger.Runs.Get(message.Owner, id);
            (string Updated, string? Checkpoint, string? Parent, string? Visit) metadata =
                writer.Execution.Runs.Execution(id)
                    .Select(r => (r.Updated, r.CheckpointAt, r.Parent, r.Visit)).Single();
            string? terminal = Blocks.BlockValue(id, "reply.operation");
            OperationalValue<JsonElement>? operation = terminal == null
                ? (OperationalValue<JsonElement>?)null
                : JsonSerializer.Deserialize<OperationalValue<JsonElement>>(
                    terminal,
                    WorkflowDesign.Json);
            string? resultCase = operation switch
            {
                OperationalFailure => "failure",
                OperationalCancelled => "cancelled",
                _ => run.State == "completed" ? "success" : null
            };
            JsonElement? failure = operation is OperationalFailure failed
                ? JsonSerializer.SerializeToElement(failed, JsonSerializerOptions.Web)
                : null;
            JsonElement? cancellation = operation is OperationalCancelled cancelled
                ? JsonSerializer.SerializeToElement(cancelled, JsonSerializerOptions.Web)
                : null;
            return new(
                id,
                run.Workflow,
                run.WorkflowVersion,
                run.State,
                run.CreatedAt,
                metadata.Updated,
                metadata.Checkpoint,
                metadata.Parent,
                metadata.Visit,
                run.Outcome,
                run.Result,
                run.Reason,
                accounting.UsageForRun(id),
                resultCase,
                failure,
                cancellation);
        }
    }
}

internal sealed record ExecutionsQuery(
    string Owner,
    string? After = null,
    int Limit = 50,
    string? Workflow = null,
    string? Status = null) : IQuery<RecordPage<ExecutionRecord>>;

internal sealed class ExecutionsHandler(
    SqliteExecutionRecords ledger) : QueryHandler<ExecutionsQuery, RecordPage<ExecutionRecord>>
{
    /// <inheritdoc />
    protected override RecordPage<ExecutionRecord> Execute(ExecutionsQuery request) =>
        ledger.ReadExecutions(
            request.Owner,
            request.After,
            request.Limit,
            request.Workflow,
            request.Status);
}
