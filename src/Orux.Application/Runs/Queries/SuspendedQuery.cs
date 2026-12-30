namespace Orux.Application.Runs.Queries;

internal sealed record SuspendedQuery() : IQuery<List<Run>>;

internal sealed class SuspendedHandler(IRunDispatchReader reader)
    : ISyncQueryHandler<SuspendedQuery, List<Run>>
{
    /// <inheritdoc />
    public Result<List<Run>> Handle(SuspendedQuery message, CancellationToken cancellation) =>
        Result<List<Run>>.Success(reader.Suspended());
}

/// <summary>Dispatches Suspended requests.</summary>
public static class SuspendedQueryExtensions
{
    /// <summary>Reads the Suspended projection.</summary>
    public static List<Run> Suspended(this IQueryBus queries) =>
        queries.Get<SuspendedQuery, List<Run>>(new()).Require();
}
