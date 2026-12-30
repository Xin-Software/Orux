using Orux.Core;

namespace Orux.Application.ExecutionQueries;

/// <summary>Reads record change.</summary>
public sealed record RecordChangeQuery(string Owner, string Run)
    : IQuery<ExecutionRecordChange>;

internal sealed class RecordChangeHandler(
    IExecutionReader executionReader)
    : ISyncQueryHandler<RecordChangeQuery, ExecutionRecordChange>
{
    /// <inheritdoc />
    public Result<ExecutionRecordChange> Handle(
        RecordChangeQuery message,
        CancellationToken cancellation)
    {
        return Result<ExecutionRecordChange>.Success(
            executionReader.RecordChange(message.Run, message.Owner)
            ?? throw new ApiError(404, "unknown_run"));
    }
}
