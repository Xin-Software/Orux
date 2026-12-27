namespace Orux.Application.RunQueries;

internal sealed record RunningRecoveriesQuery() : IQuery<List<Run>>;

internal sealed class RunningRecoveriesHandler(IRunDispatchReader reader)
    : ISyncQueryHandler<RunningRecoveriesQuery, List<Run>>
{
    /// <inheritdoc />
    public Result<List<Run>> Handle(
        RunningRecoveriesQuery message,
        CancellationToken cancellation) =>
        Result<List<Run>>.Success(reader.RunningRecoveries());
}
