namespace Orux.Application.RunQueries;

internal sealed record HasDelegatedResultQuery(string Run)
    : IQuery<bool>;

internal sealed class HasDelegatedResultHandler(
    IDispatchReader dispatchReader,
    ILedgerReader ledgerReader)
    : ISyncQueryHandler<HasDelegatedResultQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(HasDelegatedResultQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        lock (ledgerReader.Sync)
            return Result<bool>.Success(dispatchReader.GetValueByRun(run) is string);
    }
}
