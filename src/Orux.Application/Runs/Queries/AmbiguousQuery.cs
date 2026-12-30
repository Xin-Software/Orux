namespace Orux.Application.Runs.Queries;

internal sealed record AmbiguousQuery(string Run)
    : IQuery<bool>;

internal sealed class AmbiguousHandler(AmbiguityReader reader)
    : ISyncQueryHandler<AmbiguousQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(AmbiguousQuery message, CancellationToken cancellation) =>
        Result<bool>.Success(reader.Ambiguous(message.Run));
}

internal sealed class AmbiguityReader(IUsageReader usage, ExecutionRecovery recovery)
{
    internal bool Ambiguous(string run) =>
        usage.UsageForRun(run, false).Unsettled > 0 || recovery.AmbiguousEffects(run);
}

/// <summary>Dispatches Ambiguous requests.</summary>
public static class AmbiguousQueryExtensions
{
    /// <summary>Reads the Ambiguous projection.</summary>
    public static bool Ambiguous(this IQueryBus queries, string run) =>
        queries.Get<AmbiguousQuery, bool>(new(run)).Require();
}
