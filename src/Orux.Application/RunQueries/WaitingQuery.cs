namespace Orux.Application.RunQueries;

internal sealed record WaitingQuery(string Parent, string Visit)
    : IQuery<bool>;

internal sealed class WaitingHandler(
    IExecutionReader executionReader,
    ILedgerReader ledgerReader)
    : ISyncQueryHandler<WaitingQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(WaitingQuery message, CancellationToken cancellation)
    {
        lock (ledgerReader.Sync)
            return Result<bool>.Success(
                executionReader.IsWaiting(message.Parent, message.Visit));
    }
}
