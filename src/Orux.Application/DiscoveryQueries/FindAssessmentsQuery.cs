namespace Orux.Application.DiscoveryQueries;

/// <summary>Requests find assessments data.</summary>
public sealed record FindAssessmentsQuery(string Query)
    : IQuery<object>;

internal sealed class FindAssessmentsHandler(
    ILedgerReader ledgerReader,
    DiscoveryCycle ledger)
    : ISyncQueryHandler<FindAssessmentsQuery, object>
{
    /// <inheritdoc />
    public Result<object> Handle(FindAssessmentsQuery message, CancellationToken cancellation)
    {
        string query = message.Query;
        lock (ledgerReader.Sync)
            return Result<object>.Success(ledger.Assessments(query));
    }
}
