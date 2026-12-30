namespace Orux.Application.Runs.Queries;

/// <summary>Lists runs for an owner.</summary>
public sealed record ListRunsQuery(string Owner) : IQuery<List<Run>>;

internal sealed class ListRunsHandler(IRunReader reader)
    : ISyncQueryHandler<ListRunsQuery, List<Run>>
{
    /// <inheritdoc />
    public Result<List<Run>> Handle(ListRunsQuery query, CancellationToken cancellation) =>
        Result<List<Run>>.Success(reader.List(query.Owner));
}
