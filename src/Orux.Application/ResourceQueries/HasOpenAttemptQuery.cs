namespace Orux.Application.ResourceQueries;

internal sealed record HasOpenAttemptQuery(string Run)
    : IQuery<bool>;

internal sealed class HasOpenAttemptHandler(
    LedgerStorage writer,
    LedgerAccounting ledger)
    : IQueryHandler<HasOpenAttemptQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(HasOpenAttemptQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        lock (writer.Sync)
            return Result<bool>.Success(ledger.UsageForRun(run).Unsettled > 0);
    }
}
