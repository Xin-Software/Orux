namespace Orux.Application.Sessions.Commands;

internal sealed record SessionBoundaryCommand(
    string Run,
    string Block,
    string? Winner)
    : ICommand<string?>;

internal sealed class SessionBoundaryHandler(
    IContextStore contextStore,
    IInvocationReader invocationData,
    IRunMetadataReader metadata,
    SessionContexts sessionContexts)
    : ISyncCommandHandler<SessionBoundaryCommand, string?>
{
    /// <inheritdoc />
    public Result<string?> Handle(SessionBoundaryCommand message, CancellationToken cancellation)
    {
        string run = message.Run;
        if (!contextStore.HasId(run))
        {
            string root = invocationData.TraceParent(run).SingleOrDefault()?.Root ?? run;
            if (metadata.GetSessionById(root) is string)
                throw new InvalidDataException("missing_session_context");
            return Result<string?>.Success(null);
        }
        if (contextStore.Load(run)?.Error is string error)
            return Result<string?>.Success(error);
        return Result<string?>.Success(
            sessionContexts.ReconcileBranches(run, message.Block, message.Winner));
    }
}
