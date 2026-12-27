namespace Orux.Application.RunQueries;

internal sealed record IsCancellingQuery(string Run)
    : IQuery<bool>;

internal sealed class IsCancellingHandler(
    IExecutionReader executionReader,
    ILedgerReader ledgerReader)
    : IQueryHandler<IsCancellingQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(IsCancellingQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        lock (ledgerReader.Sync)
            return Result<bool>.Success(executionReader.GetStateById(run) as string ==
                "cancelling");
    }
}
