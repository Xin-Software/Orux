namespace Orux.Application.WorkflowQueries;

internal sealed record BlockVersionQuery(string Run)
    : IQuery<string>;

internal sealed class BlockVersionHandler(
    IExecutionReader executionReader,
    ILedgerReader ledgerReader)
    : ISyncQueryHandler<BlockVersionQuery, string>
{
    /// <inheritdoc />
    public Result<string> Handle(BlockVersionQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        lock (ledgerReader.Sync)
            return Result<string>.Success((string)executionReader.GetVersionById(run)!);
    }
}
