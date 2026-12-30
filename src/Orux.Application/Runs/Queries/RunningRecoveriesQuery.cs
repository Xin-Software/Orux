namespace Orux.Application.Runs.Queries;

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

/// <summary>Dispatches RunningRecoveries requests.</summary>
public static class RunningRecoveriesQueryExtensions
{
    /// <summary>Reads the RunningRecoveries projection.</summary>
    public static List<Run> RunningRecoveries(this IQueryBus queries) =>
        queries.Get<RunningRecoveriesQuery, List<Run>>(new()).Require();
}
