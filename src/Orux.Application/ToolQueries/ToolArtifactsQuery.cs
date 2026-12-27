namespace Orux.Application.ToolQueries;

internal sealed record ToolArtifactsQuery(string Owner, string Run)
    : IQuery<object>;

internal sealed class ToolArtifactsHandler(
    IDispatchReader dispatchReader,
    ILedgerReader ledgerReader,
    LedgerToolOperations ledger)
    : ISyncQueryHandler<ToolArtifactsQuery, object>
{
    /// <inheritdoc />
    public Result<object> Handle(ToolArtifactsQuery message, CancellationToken cancellation)
    {
        lock (ledgerReader.Sync)
        {
            ledger.Runs.Get(message.Owner, message.Run);
            return Result<object>.Success(dispatchReader.ToolArtifacts(
                       message.Run,
                       DateTimeOffset.UtcNow.ToUnixTimeSeconds()).Select(r =>
                           new
                           {
                               id = r.Id,
                               bytes = r.Size,
                               expires = DateTimeOffset.FromUnixTimeSeconds(
                               r.Expires)
                           }).ToList());
        }
    }
}
