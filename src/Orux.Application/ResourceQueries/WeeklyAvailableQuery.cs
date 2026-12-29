namespace Orux.Application.ResourceQueries;

internal sealed record WeeklyAvailableQuery()
    : IQuery<bool>;

internal sealed class WeeklyAvailableHandler(WeeklyAvailabilityReader reader)
    : ISyncQueryHandler<WeeklyAvailableQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(
        WeeklyAvailableQuery message,
        CancellationToken cancellation) =>
        Result<bool>.Success(reader.Read(message));
}

internal sealed class WeeklyAvailabilityReader(
    IAccountingProjection ledger)
{
    internal bool Read(WeeklyAvailableQuery message)
    {
        return ledger.Limits.Weekly is not { } policy
            || ledger.ReadBalance(ledger.Period()).Restriction(policy) == null;
    }
}
