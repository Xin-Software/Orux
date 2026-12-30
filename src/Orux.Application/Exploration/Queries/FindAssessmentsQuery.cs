namespace Orux.Application.Exploration.Queries;

/// <summary>Requests find assessments data.</summary>
public sealed record FindAssessmentsQuery(string Query)
    : IQuery<List<Assessment>>;

internal sealed class FindAssessmentsHandler(
    DiscoveryCycleReader ledger)
    : ISyncQueryHandler<FindAssessmentsQuery, List<Assessment>>
{
    /// <inheritdoc />
    public Result<List<Assessment>> Handle(
        FindAssessmentsQuery message,
        CancellationToken cancellation)
    {
        string query = message.Query;
        return Result<List<Assessment>>.Success(ledger.Assessments(query));
    }
}
