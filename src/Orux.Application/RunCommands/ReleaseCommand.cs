namespace Orux.Application.RunCommands;

internal sealed record ReleaseCommand(string Run)
    : ICommand<int>;

internal sealed class ReleaseHandler(
    IExecutionStore executionStore,
    LedgerToolOperations Tools,
    WorkflowCalls Calls)
    : ISyncCommandHandler<ReleaseCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(ReleaseCommand message, CancellationToken cancellation)
    {
        string run = message.Run;
        executionStore.ReleaseDispatch(run);
        Tools.ReleaseIfIdle(Calls.TraceParent(run).Root);
        return Result<int>.Success(0);
    }
}
