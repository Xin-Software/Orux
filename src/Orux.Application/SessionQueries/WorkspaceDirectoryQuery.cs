namespace Orux.Application.SessionQueries;

internal sealed record WorkspaceDirectoryQuery(string Run)
    : IQuery<string?>;

internal sealed class WorkspaceDirectoryHandler(
    ISessionStateReader sessionReader,
    ISessionsProjection ledger)
    : ISyncQueryHandler<WorkspaceDirectoryQuery, string?>
{
    /// <inheritdoc />
    public Result<string?> Handle(WorkspaceDirectoryQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        return Result<string?>.Success(sessionReader.ReadWorkspaceDirectory(
            ledger.SessionRun(run)));
    }
}
