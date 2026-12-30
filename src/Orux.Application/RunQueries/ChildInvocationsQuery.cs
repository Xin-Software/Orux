using Orux.Core;
using static Orux.Application.Records.ExecutionRecords;

namespace Orux.Application.RunQueries;

/// <summary>Reads child invocations.</summary>
public sealed record ChildInvocationsQuery(
    string Owner,
    string Parent,
    string? After,
    int Limit)
    : IQuery<RecordPage<Invocation>>;

internal sealed class ChildInvocationsHandler(ChildInvocationsReader reader)
    : ISyncQueryHandler<ChildInvocationsQuery, RecordPage<Invocation>>
{
    /// <inheritdoc />
    public Result<RecordPage<Invocation>> Handle(
        ChildInvocationsQuery message,
        CancellationToken cancellation) =>
        Result<RecordPage<Invocation>>.Success(reader.Read(message));
}

internal sealed class ChildInvocationsReader(
    IRunReader runs,
    ReadInvocationsReader readInvocationsReader,
    IExecutionReader executionReader)
{
    internal RecordPage<Invocation> Read(ChildInvocationsQuery message)
    {
        string parent = message.Parent;
        string? after = message.After;
        int limit = message.Limit;
        runs.RequireRun(message.Owner, parent);
        if (limit is < 1 or > 100 || after?.Length > 128)
            throw new ApiError(
                422,
                "invalid_record_page");
        long cursor = after == null ? 0 : Convert.ToInt64(
            executionReader.ReadChildInvocations(parent, after)
            ?? throw new ApiError(422, "invalid_record_cursor"));
        List<long> sizes = executionReader.ChildInvocations(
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
        return
            new(rows, sizes.Count > count ? rows[^1].Child : null);
    }
}
