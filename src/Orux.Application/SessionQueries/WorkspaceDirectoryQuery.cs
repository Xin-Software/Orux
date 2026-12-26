namespace Orux.Application.SessionQueries;

internal sealed record WorkspaceDirectoryQuery(string Run)
    : IQuery<string?>;

internal sealed class WorkspaceDirectoryHandler(
    SessionTables sessionTables,
    LedgerStorage writer,
    LedgerSessions ledger)
    : IQueryHandler<WorkspaceDirectoryQuery, string?>
{
    /// <inheritdoc />
    public Result<string?> Handle(WorkspaceDirectoryQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        lock (writer.Sync)
            return Result<string?>.Success(sessionTables.ChildSessions.ReadWorkspaceDirectory(
                ledger.SessionRun(run)) as string);
    }
}
