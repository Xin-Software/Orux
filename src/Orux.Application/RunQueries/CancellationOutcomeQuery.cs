namespace Orux.Application.RunQueries;

internal sealed record CancellationOutcomeQuery(string Run)
    : IQuery<string>;

internal sealed class CancellationOutcomeHandler(
    ExecutionTables executionTables,
    LedgerStorage writer,
    EventIngressStore ledger)
    : IQueryHandler<CancellationOutcomeQuery, string>
{
    /// <inheritdoc />
    public Result<string> Handle(CancellationOutcomeQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        lock (writer.Sync)
        {
            if (ledger.KnownRemoteFailure(run))
                return Result<string>.Success("failed");

            if (executionTables.Runs.HasRemoteCancellations(run) != null)
                return Result<string>.Success("cancelled");

            return Result<string>.Success(ledger.Runs.Ambiguous(run) ? "uncertain" : "cancelled");
        }
    }
}
