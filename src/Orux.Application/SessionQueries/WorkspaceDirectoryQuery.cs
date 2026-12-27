namespace Orux.Application.SessionQueries;

internal sealed record WorkspaceDirectoryQuery(string Run)
    : IQuery<string?>;

internal sealed class WorkspaceDirectoryHandler(
    ISessionStateReader sessionReader,
    ILedgerReader ledgerReader,
    LedgerSessions ledger)
    : IQueryHandler<WorkspaceDirectoryQuery, string?>
{
    /// <inheritdoc />
    public Result<string?> Handle(WorkspaceDirectoryQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        lock (ledgerReader.Sync)
            return Result<string?>.Success(sessionReader.ReadWorkspaceDirectory(
                ledger.SessionRun(run)) as string);
    }
}
