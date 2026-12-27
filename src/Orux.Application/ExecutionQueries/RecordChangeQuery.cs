using Orux.Core;

namespace Orux.Application.ExecutionQueries;

internal sealed record RecordChangeQuery(string Owner, string Run)
    : IQuery<ExecutionRecordChange>;

internal sealed class RecordChangeHandler(
    IExecutionReader executionReader,
    ILedgerReader ledgerReader)
    : ISyncQueryHandler<RecordChangeQuery, ExecutionRecordChange>
{
    /// <inheritdoc />
    public Result<ExecutionRecordChange> Handle(
        RecordChangeQuery message,
        CancellationToken cancellation)
    {
        lock (ledgerReader.Sync)
        {
            return Result<ExecutionRecordChange>.Success(
                executionReader.RecordChange(message.Run, message.Owner)
                ?? throw new ApiError(404, "unknown_run"));
        }
    }
}
