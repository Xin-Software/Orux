namespace Orux.Application.Records.Queries;

/// <summary>Reads record change.</summary>
public sealed record RecordChangeQuery(string Owner, string Run)
    : IQuery<ExecutionRecordChange>;

internal sealed class RecordChangeHandler(
    IRunMetadataReader metadata)
    : ISyncQueryHandler<RecordChangeQuery, ExecutionRecordChange>
{
    /// <inheritdoc />
    public Result<ExecutionRecordChange> Handle(
        RecordChangeQuery message,
        CancellationToken cancellation)
    {
        return Result<ExecutionRecordChange>.Success(
            metadata.RecordChange(message.Run, message.Owner)
            ?? throw new ApiError(404, "unknown_run"));
    }
}
