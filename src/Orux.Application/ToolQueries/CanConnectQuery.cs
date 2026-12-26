namespace Orux.Application.ToolQueries;

internal sealed record CanConnectQuery(string Run)
    : IQuery<bool>;

internal sealed class CanConnectHandler(
    LedgerStorage writer,
    LedgerToolOperations ledger)
    : IQueryHandler<CanConnectQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(CanConnectQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        lock (writer.Sync)
            return Result<bool>.Success(ledger.Profiles.CommandProfile(run) != null);
    }
}
