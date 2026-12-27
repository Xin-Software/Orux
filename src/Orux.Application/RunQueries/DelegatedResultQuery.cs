namespace Orux.Application.RunQueries;

internal sealed record DelegatedResultQuery(string Run)
    : IQuery<string>;

internal sealed class DelegatedResultHandler(
    IDispatchReader dispatchReader,
    ILedgerReader ledgerReader)
    : IQueryHandler<DelegatedResultQuery, string>
{
    /// <inheritdoc />
    public Result<string> Handle(DelegatedResultQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        lock (ledgerReader.Sync)
            return Result<string>.Success(dispatchReader.GetValueByRun(run) as string
                ?? throw new InvalidOperationException("missing_external_result"));
    }
}
