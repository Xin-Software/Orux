namespace Orux.Application.SessionCommands;

internal sealed record SessionBoundaryCommand(
    string Run,
    string Block,
    string? Winner)
    : ICommand<string?>;

internal sealed class SessionBoundaryHandler(
    IContextStore contextStore,
    IExecutionStore executionStore,
    SessionContexts sessionContexts)
    : ISyncCommandHandler<SessionBoundaryCommand, string?>
{
    /// <inheritdoc />
    public Result<string?> Handle(SessionBoundaryCommand message, CancellationToken cancellation)
    {
        string run = message.Run;
        if (!contextStore.HasId(run))
        {
            string root = executionStore.TraceParent(run).SingleOrDefault()?.Root ?? run;
            if (executionStore.GetSessionById(root) is string)
                throw new InvalidDataException("missing_session_context");
            return Result<string?>.Success(null);
        }
        if (contextStore.Load(run)?.Error is string error)
            return Result<string?>.Success(error);
        return Result<string?>.Success(
            sessionContexts.ReconcileBranches(run, message.Block, message.Winner));
    }
}
