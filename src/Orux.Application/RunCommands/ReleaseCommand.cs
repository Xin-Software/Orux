namespace Orux.Application.RunCommands;

internal sealed record ReleaseCommand(string Run)
    : ICommand<int>;

internal sealed class ReleaseHandler(
    IExecutionStore executionStore,
    SessionCheckouts sessionCheckouts,
    InvocationHistory invocationHistory)
    : ISyncCommandHandler<ReleaseCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(ReleaseCommand message, CancellationToken cancellation)
    {
        string run = message.Run;
        executionStore.ReleaseDispatch(run);
        sessionCheckouts.ReleaseIfIdle(invocationHistory.TraceParent(run).Root);
        return Result<int>.Success(0);
    }
}
