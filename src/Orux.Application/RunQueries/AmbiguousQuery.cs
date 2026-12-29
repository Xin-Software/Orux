namespace Orux.Application.RunQueries;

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
