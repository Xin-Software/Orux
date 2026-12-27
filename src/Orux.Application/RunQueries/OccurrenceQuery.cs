using static Orux.Application.Ledger.LedgerExecutionRecords;
using Orux.Core;

namespace Orux.Application.RunQueries;

internal sealed record OccurrenceQuery(
    string Owner,
    string Run,
    string Id)
    : IQuery<ActivityOccurrence>;

internal sealed class OccurrenceHandler(
    IExecutionReader executionReader,
    ILedgerReader ledgerReader,
    LedgerExecutionRecords ledger)
    : ISyncQueryHandler<OccurrenceQuery, ActivityOccurrence>
{
    /// <inheritdoc />
    public Result<ActivityOccurrence> Handle(
        OccurrenceQuery message,
        CancellationToken cancellation)
    {
        lock (ledgerReader.Sync)
        {
            ledger.Runs.Get(message.Owner, message.Run);
            return Result<ActivityOccurrence>.Success(
                executionReader.Occurrence(message.Run, message.Id)
                .Select(ReadOccurrence).SingleOrDefault()
                    ?? throw new ApiError(404, "unknown_occurrence"));
        }
    }
}
