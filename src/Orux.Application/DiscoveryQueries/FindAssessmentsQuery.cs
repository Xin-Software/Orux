namespace Orux.Application.DiscoveryQueries;

/// <summary>Requests find assessments data.</summary>
public sealed record FindAssessmentsQuery(string Query)
    : IQuery<object>;

internal sealed class FindAssessmentsHandler(
    LedgerStorage writer,
    DiscoveryCycle ledger)
    : IQueryHandler<FindAssessmentsQuery, object>
{
    /// <inheritdoc />
    public Result<object> Handle(FindAssessmentsQuery message, CancellationToken cancellation)
    {
        string query = message.Query;
        lock (writer.Sync)
            return Result<object>.Success(ledger.Assessments(query));
    }
}
