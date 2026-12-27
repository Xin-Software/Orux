namespace Orux.Application.RunQueries;

internal sealed record CancellationOutcomeQuery(string Run)
    : IQuery<string>;

internal sealed class CancellationOutcomeHandler(
    IExecutionReader executionReader,
    ILedgerReader ledgerReader,
    EventIngressStore ledger)
    : IQueryHandler<CancellationOutcomeQuery, string>
{
    /// <inheritdoc />
    public Result<string> Handle(CancellationOutcomeQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        lock (ledgerReader.Sync)
        {
            if (ledger.KnownRemoteFailure(run))
                return Result<string>.Success("failed");

            if (executionReader.HasRemoteCancellations(run) != null)
                return Result<string>.Success("cancelled");

            return Result<string>.Success(ledger.Runs.Ambiguous(run) ? "uncertain" : "cancelled");
        }
    }
}
