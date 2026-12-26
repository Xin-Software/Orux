using Orux.Core;

namespace Orux.Application.ExecutionQueries;

internal sealed record RecordChangeQuery(string Owner, string Run)
    : IQuery<ExecutionRecordChange>;

internal sealed class RecordChangeHandler(
    ExecutionTables executionTables,
    LedgerStorage writer)
    : IQueryHandler<RecordChangeQuery, ExecutionRecordChange>
{
    /// <inheritdoc />
    public Result<ExecutionRecordChange> Handle(
        RecordChangeQuery message,
        CancellationToken cancellation)
    {
        lock (writer.Sync)
        {
            return Result<ExecutionRecordChange>.Success(
                executionTables.Runs.RecordChange(message.Run, message.Owner)
                .Select(r => new ExecutionRecordChange(message.Run, r.RecordRevision, r.State))
                    .SingleOrDefault()
                ?? throw new ApiError(404, "unknown_run"));
        }
    }
}
