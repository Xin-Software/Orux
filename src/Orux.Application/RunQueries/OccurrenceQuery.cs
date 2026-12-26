using static Orux.Application.Ledger.LedgerExecutionRecords;
using Orux.Core;

namespace Orux.Application.RunQueries;

internal sealed record OccurrenceQuery(
    string Owner,
    string Run,
    string Id)
    : IQuery<ActivityOccurrence>;

internal sealed class OccurrenceHandler(
    ExecutionTables executionTables,
    LedgerStorage writer,
    LedgerExecutionRecords ledger)
    : IQueryHandler<OccurrenceQuery, ActivityOccurrence>
{
    /// <inheritdoc />
    public Result<ActivityOccurrence> Handle(
        OccurrenceQuery message,
        CancellationToken cancellation)
    {
        lock (writer.Sync)
        {
            ledger.Runs.Get(message.Owner, message.Run);
            return Result<ActivityOccurrence>.Success(
                executionTables.ActivityOccurrences.Occurrence(message.Run, message.Id)
                .Select(ReadOccurrence).SingleOrDefault()
                    ?? throw new ApiError(404, "unknown_occurrence"));
        }
    }
}
