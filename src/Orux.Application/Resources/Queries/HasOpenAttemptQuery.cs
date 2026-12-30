namespace Orux.Application.Resources.Queries;

internal sealed record HasOpenAttemptQuery(string Run)
    : IQuery<bool>;

internal sealed class HasOpenAttemptHandler(
    IUsageReader ledger)
    : ISyncQueryHandler<HasOpenAttemptQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(HasOpenAttemptQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        return Result<bool>.Success(ledger.UsageForRun(run, false).Unsettled > 0);
    }
}

/// <summary>Dispatches HasOpenAttempt requests.</summary>
public static class HasOpenAttemptQueryExtensions
{
    /// <summary>Reads the HasOpenAttempt projection.</summary>
    public static bool HasOpenAttempt(this IQueryBus queries, string run) =>
        queries.Get<HasOpenAttemptQuery, bool>(new(run)).Require();
}
