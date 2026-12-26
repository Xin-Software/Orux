namespace Orux.Application.RunCommands;

internal sealed record ReleaseCommand(string Run)
    : ICommand<int>;

internal sealed class ReleaseHandler(
    ExecutionTables executionTables,
    LedgerToolOperations Tools,
    WorkflowCalls Calls)
    : ICommandHandler<ReleaseCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(ReleaseCommand message, CancellationToken cancellation)
    {
        string run = message.Run;
        executionTables.Dispatching.DeleteRelease(run);
        Tools.ReleaseIfIdle(Calls.TraceParent(run).Root);
        return Result<int>.Success(0);
    }
}
