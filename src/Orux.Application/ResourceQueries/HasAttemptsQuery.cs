namespace Orux.Application.ResourceQueries;

internal sealed record HasAttemptsQuery(string Run)
    : IQuery<bool>;

internal sealed class HasAttemptsHandler(
    LedgerStorage writer,
    LedgerAccounting ledger)
    : IQueryHandler<HasAttemptsQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(HasAttemptsQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        lock (writer.Sync)
            return Result<bool>.Success(ledger.UsageForRun(run).Calls > 0);
    }
}
