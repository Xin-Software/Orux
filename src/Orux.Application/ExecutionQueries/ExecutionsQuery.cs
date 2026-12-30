using static Orux.Application.Records.ExecutionRecords;
using Orux.Core;
namespace Orux.Application.ExecutionQueries;

/// <summary>Reads executions.</summary>
public sealed record ExecutionsQuery(
    string Owner,
    string? After = null,
    int Limit = 50,
    string? Workflow = null,
    string? Status = null) : IQuery<RecordPage<ExecutionRecord>>;

internal sealed class ExecutionsHandler(
    IExecutionReader executionReader,
    ExecutionDetailsReader details)
    : ISyncQueryHandler<ExecutionsQuery, RecordPage<ExecutionRecord>>
{
    /// <inheritdoc />
    public Result<RecordPage<ExecutionRecord>> Handle(
        ExecutionsQuery request,
        CancellationToken cancellation) =>
        Result<RecordPage<ExecutionRecord>>.Success(ReadExecutions(
            request.Owner,
            request.After,
            request.Limit,
            request.Workflow,
            request.Status));

    private RecordPage<ExecutionRecord> ReadExecutions(
        string owner,
        string? after = null,
        int limit = 50,
        string? workflow = null,
        string? status = null)
    {
        if (limit is < 1 or > 100
            || after?.Length > 128 || workflow?.Length > 128 || status?.Length > 32)
            throw new ApiError(422, "invalid_record_page");
        long cursor = after == null
            ? long.MaxValue
            : Convert.ToInt64(
                executionReader.ReadExecutions(owner, after)
                    ?? throw new ApiError(422, "invalid_record_cursor"));
        List<(string Id, long Bytes)> ids = executionReader.Executions(
                            owner,
                            cursor,
                            workflow,
                            status,
                            limit + 1).Select(r => (Id: r.Id, Bytes: r.Size)).ToList();
        int count = ResultPageSize(ids.Select(item => item.Bytes), limit);
        return new(
            ids.Take(count).Select(item => details.Read(new(owner, item.Id))).ToArray(),
            ids.Count > count ? ids[count - 1].Id : null);
    }
}
