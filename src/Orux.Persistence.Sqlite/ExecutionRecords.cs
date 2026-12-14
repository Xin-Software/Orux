using System.Text.Json;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    /// <summary>Gets the current record revision and state for a run owned by the caller.</summary>
    public ExecutionRecordChange RecordChange(string owner, string run)
    {
        lock (writer.Sync)
        {
            return writer
                    .Rows(
                        "SELECT record_revision,state FROM runs WHERE id=$0 AND owner=$1",
                        r => new ExecutionRecordChange(run, r.GetInt64(0), r.GetString(1)),
                        run,
                        owner
                    )
                    .SingleOrDefault()
                ?? throw new ApiError(404, "unknown_run");
        }
    }

    /// <summary>Records the most recent checkpoint observation for a run.</summary>
    public void CheckpointObserved(string run) => writer.Write(
        () =>
        {
            writer.Changed(run);
            return writer.Exec("UPDATE runs SET checkpoint_at=$1 WHERE id=$0", run, Now());
        }
    );

    /// <summary>Gets the execution record for a run owned by the caller.</summary>
    public ExecutionRecord Execution(string owner, string id)
    {
        lock (writer.Sync)
        {
            Run run = Get(owner, id);
            (string Updated, string? Checkpoint, string? Parent, string? Visit) metadata =
                writer.Rows(
                    """
                    SELECT r.updated,r.checkpoint_at,i.parent,i.visit
                    FROM runs r LEFT JOIN invocations i ON i.child=r.id WHERE r.id=$0
                    """,
                    r => (r.GetString(0), Text(r, 1), Text(r, 2), Text(r, 3)),
                    id
                ).Single();
            string? terminal = BlockValue(id, "reply.operation");
            OperationalValue<JsonElement>? operation = terminal == null
                ? (OperationalValue<JsonElement>?)null
                : JsonSerializer.Deserialize<OperationalValue<JsonElement>>(
                    terminal,
                    WorkflowDesign.Json
                );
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
            JsonElement? result = run.TypedResult;
            if (run.TypedResult.ValueKind == JsonValueKind.Undefined)
                result = run.Result == null ? null : JsonSerializer.SerializeToElement(run.Result);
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
                result,
                run.Reason,
                accounting.UsageForRun(id),
                resultCase,
                failure,
                cancellation
            );
        }
    }

    // Size the page before reading the results. One historical result must
    // remain retrievable even after the administrator reduces the admission policy.
    private static int ResultPageSize(IEnumerable<long> sizes, int limit)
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
        string? status = null
    )
    {
        if (limit is < 1 or > 100
            || after?.Length > 128 || workflow?.Length > 128 || status?.Length > 32)
            throw new ApiError(422, "invalid_record_page");
        lock (writer.Sync)
        {
            long cursor = after == null
                ? long.MaxValue
                : Convert.ToInt64(
                    writer.Scalar("SELECT rowid FROM runs WHERE owner=$0 AND id=$1", owner, after)
                        ?? throw new ApiError(422, "invalid_record_cursor")
                );
            List<(string Id, long Bytes)> ids = writer.Rows(
                """
                SELECT id ,coalesce(octet_length(result),0) FROM runs WHERE owner=$0 AND rowid<$1
                AND ($2 IS NULL OR workflow=$2) AND ($3 IS NULL OR state=$3)
                ORDER BY rowid DESC LIMIT $4
                """,
                r => (Id: r.GetString(0), Bytes: r.GetInt64(1)),
                owner,
                cursor,
                workflow,
                status,
                limit + 1
            );
            int count = ResultPageSize(ids.Select(item => item.Bytes), limit);
            return new(
                ids.Take(count).Select(item => Execution(owner, item.Id)).ToArray(),
                ids.Count > count ? ids[count - 1].Id : null
            );
        }
    }
}
