using Orux.Core;
using static Orux.Application.Ledger.LedgerExecutionRecords;

namespace Orux.Application.RunQueries;

internal sealed record ChildInvocationsQuery(
    string Owner,
    string Parent,
    string? After,
    int Limit)
    : IQuery<RecordPage<Invocation>>;

internal sealed class ChildInvocationsHandler(
    ReadInvocationsReader readInvocationsReader,
    ExecutionTables executionTables,
    LedgerStorage writer,
    WorkflowCalls ledger)
    : IQueryHandler<ChildInvocationsQuery, RecordPage<Invocation>>
{
    /// <inheritdoc />
    public Result<RecordPage<Invocation>> Handle(
        ChildInvocationsQuery message,
        CancellationToken cancellation)
    {
        string parent = message.Parent;
        string? after = message.After;
        int limit = message.Limit;
        lock (writer.Sync)
        {
            ledger.Runs.Get(message.Owner, parent);
            if (limit is < 1 or > 100 || after?.Length > 128)
                throw new ApiError(
                    422,
                    "invalid_record_page");
            long cursor = after == null ? 0 : Convert.ToInt64(
                executionTables.Invocations.ReadChildInvocations(parent, after)
                ?? throw new ApiError(422, "invalid_record_cursor"));
            List<long> sizes = executionTables.Invocations.ChildInvocations(
                                parent,
                                cursor,
                                limit + 1);
            int count = ResultPageSize(sizes, limit);
            List<Invocation> rows = readInvocationsReader.Read(new ReadInvocationsQuery(
                    parent,
                    After: cursor,
                    Limit: count,
                    Visit: null,
                    Bookmark: null));
            return Result<RecordPage<Invocation>>.Success(
                new(rows, sizes.Count > count ? rows[^1].Child : null));
        }
    }
}
