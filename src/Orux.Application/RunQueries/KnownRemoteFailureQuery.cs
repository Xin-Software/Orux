namespace Orux.Application.RunQueries;

internal sealed record KnownRemoteFailureQuery(string Run)
    : IQuery<bool>;

internal sealed class KnownRemoteFailureHandler(
    IExecutionReader executionReader,
    ILedgerReader ledgerReader)
    : IQueryHandler<KnownRemoteFailureQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(KnownRemoteFailureQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        lock (ledgerReader.Sync)
            return Result<bool>.Success(executionReader.HasExternalFailures(run) != null);
    }
}
