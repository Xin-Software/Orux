using Orux.Core;

namespace Orux.Application.RunQueries;

internal sealed record OccurrencesQuery(
    string Owner,
    string Run,
    string? After = null,
    int Limit = 50) : IQuery<RecordPage<ActivityOccurrence>>;

internal sealed class OccurrencesHandler(
    LedgerExecutionRecords ledger) : IQueryHandler<OccurrencesQuery, RecordPage<ActivityOccurrence>>
{
    /// <inheritdoc />
    public Result<RecordPage<ActivityOccurrence>> Handle(
        OccurrencesQuery request,
        CancellationToken cancellation) =>
        Result<RecordPage<ActivityOccurrence>>.Success(
            ledger.ReadOccurrences(request.Owner, request.Run, request.After, request.Limit));
}
