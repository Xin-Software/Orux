namespace Orux.Application.ToolQueries;

internal sealed record ToolArtifactQuery(
    string Owner,
    string Run,
    string Id,
    long Offset)
    : IQuery<object>;

internal sealed class ToolArtifactHandler(
    ILedgerReader ledgerReader,
    LedgerToolOperations ledger)
    : ISyncQueryHandler<ToolArtifactQuery, object>
{
    /// <inheritdoc />
    public Result<object> Handle(ToolArtifactQuery message, CancellationToken cancellation)
    {
        lock (ledgerReader.Sync)
        {
            ledger.Runs.Get(message.Owner, message.Run);
            return Result<object>.Success(
                ledger.ArtifactPage(message.Run, message.Id, message.Offset, 4096));
        }
    }
}
