namespace Orux.Application.ToolQueries;

internal sealed record ToolArtifactsQuery(string Owner, string Run)
    : IQuery<object>;

internal sealed class ToolArtifactsHandler(
    DispatchTables dispatchTables,
    LedgerStorage writer,
    LedgerToolOperations ledger)
    : IQueryHandler<ToolArtifactsQuery, object>
{
    /// <inheritdoc />
    public Result<object> Handle(ToolArtifactsQuery message, CancellationToken cancellation)
    {
        lock (writer.Sync)
        {
            ledger.Runs.Get(message.Owner, message.Run);
            return Result<object>.Success(dispatchTables.ToolArtifacts.ToolArtifacts(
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
