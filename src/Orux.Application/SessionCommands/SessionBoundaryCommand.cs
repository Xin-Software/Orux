namespace Orux.Application.SessionCommands;

internal sealed record SessionBoundaryCommand(
    string Run,
    string Block,
    string? Winner)
    : ICommand<string?>;

internal sealed class SessionBoundaryHandler(
    ContextTables contextTables,
    ExecutionTables executionTables,
    LedgerSessions ledger)
    : ICommandHandler<SessionBoundaryCommand, string?>
{
    /// <inheritdoc />
    public Result<string?> Handle(SessionBoundaryCommand message, CancellationToken cancellation)
    {
        string run = message.Run;
        if (contextTables.Contexts.HasId(run) == null)
        {
            if (
                executionTables.Runs.GetSessionById(ledger.Calls.TraceParent(run).Root)
                is string
            )
                throw new InvalidDataException("missing_session_context");
            return Result<string?>.Success(null);
        }
        if (contextTables.Contexts.GetErrorById(run) is string error)
            return Result<string?>.Success(error);
        return Result<string?>.Success(
            ledger.ReconcileBranches(run, message.Block, message.Winner));
    }
}
