namespace Orux.Application.ResourceQueries;

internal sealed record WeeklyAvailableQuery()
    : IQuery<bool>;

internal sealed class WeeklyAvailableHandler(
    LedgerStorage writer,
    LedgerAccounting ledger)
    : IQueryHandler<WeeklyAvailableQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(WeeklyAvailableQuery message, CancellationToken cancellation)
    {
        lock (writer.Sync)
            return Result<bool>.Success(ledger.Limits.Weekly is not { } policy
                || ledger.ReadBalance(ledger.Period()).Restriction(policy) == null);
    }
}
