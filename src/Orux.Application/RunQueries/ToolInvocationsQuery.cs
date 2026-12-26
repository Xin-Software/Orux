using static Orux.Application.Ledger.LedgerExecutionRecords;
using Orux.Core;

namespace Orux.Application.RunQueries;

internal sealed record ToolInvocationsQuery(
    string Owner,
    string Run,
    string? After,
    int Limit)
    : IQuery<RecordPage<ToolInvocationRecord>>;

internal sealed class ToolInvocationsHandler(
    DispatchTables dispatchTables,
    LedgerStorage writer,
    LedgerExecutionRecords ledger)
    : IQueryHandler<ToolInvocationsQuery, RecordPage<ToolInvocationRecord>>
{
    /// <inheritdoc />
    public Result<RecordPage<ToolInvocationRecord>> Handle(
        ToolInvocationsQuery message,
        CancellationToken cancellation)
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
                null ? null : dispatchTables.ToolApprovals
                    .ReadToolInvocations(run, after) as string
                ?? throw new ApiError(422, "invalid_record_cursor");
            List<ToolInvocationRecord> rows = dispatchTables.ToolApprovals.ToolInvocations(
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
            return Result<RecordPage<ToolInvocationRecord>>.Success(
                new(rows.Take(limit).ToArray(), rows.Count > limit ? rows[limit - 1].Id : null));
        }
    }
}
