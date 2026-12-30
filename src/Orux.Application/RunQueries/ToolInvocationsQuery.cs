using static Orux.Application.Records.ExecutionRecords;
using Orux.Core;

namespace Orux.Application.RunQueries;

/// <summary>Reads tool invocations.</summary>
public sealed record ToolInvocationsQuery(
    string Owner,
    string Run,
    string? After,
    int Limit)
    : IQuery<RecordPage<ToolInvocationRecord>>;

internal sealed class ToolInvocationsHandler(ToolInvocationsReader reader)
    : ISyncQueryHandler<ToolInvocationsQuery, RecordPage<ToolInvocationRecord>>
{
    /// <inheritdoc />
    public Result<RecordPage<ToolInvocationRecord>> Handle(
        ToolInvocationsQuery message,
        CancellationToken cancellation) =>
        Result<RecordPage<ToolInvocationRecord>>.Success(reader.Read(message));
}

internal sealed class ToolInvocationsReader(
    IRunReader runs,
    IDispatchReader dispatchReader)
{
    internal RecordPage<ToolInvocationRecord> Read(ToolInvocationsQuery message)
    {
        string run = message.Run;
        string? after = message.After;
        int limit = message.Limit;
        runs.RequireRun(message.Owner, run);
        if (limit is < 1 or > 100 || after?.Length > 128)
            throw new ApiError(
                422,
                "invalid_record_page");
        string? start = after ==
            null ? null : dispatchReader.ReadToolInvocations(run, after)
            ?? throw new ApiError(422, "invalid_record_cursor");
        List<ToolInvocationRecord> rows = dispatchReader.ToolInvocations(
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
        return
            new(rows.Take(limit).ToArray(), rows.Count > limit ? rows[limit - 1].Id : null);
    }
}
