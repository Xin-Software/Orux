namespace Orux.Application.RunQueries;

internal sealed record SuspendedQuery() : IQuery<List<Run>>;

internal sealed class SuspendedHandler(IRunDispatchReader reader)
    : ISyncQueryHandler<SuspendedQuery, List<Run>>
{
    /// <inheritdoc />
    public Result<List<Run>> Handle(SuspendedQuery message, CancellationToken cancellation) =>
        Result<List<Run>>.Success(reader.Suspended());
}
