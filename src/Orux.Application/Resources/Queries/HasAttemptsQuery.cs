namespace Orux.Application.Resources.Queries;

internal sealed record HasAttemptsQuery(string Run)
    : IQuery<bool>;

internal sealed class HasAttemptsHandler(
    IUsageReader ledger)
    : ISyncQueryHandler<HasAttemptsQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(HasAttemptsQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        return Result<bool>.Success(ledger.UsageForRun(run, false).Calls > 0);
    }
}

/// <summary>Dispatches HasAttempts requests.</summary>
public static class HasAttemptsQueryExtensions
{
    /// <summary>Reads the HasAttempts projection.</summary>
    public static bool HasAttempts(this IQueryBus queries, string run) =>
        queries.Get<HasAttemptsQuery, bool>(new(run)).Require();
}
