namespace Orux.Application.SessionQueries;

internal sealed record DefaultQuery(string Owner)
    : IQuery<string?>;

internal sealed class DefaultHandler(
    SessionTables sessionTables,
    LedgerStorage writer)
    : IQueryHandler<DefaultQuery, string?>
{
    /// <inheritdoc />
    public Result<string?> Handle(DefaultQuery message, CancellationToken cancellation)
    {
        string owner = message.Owner;
        lock (writer.Sync)
            return Result<string?>.Success(
                sessionTables.Preferences.GetWorkflowByOwner(owner) as string);
    }
}
