namespace Orux.Application.RunCommands;

internal sealed record ReleaseCommand(string Run)
    : ICommand<int>;

internal sealed class ReleaseHandler(
    IExecutionStore executionStore,
    SessionCheckouts sessionCheckouts,
    InvocationOriginReader reader)
    : ISyncCommandHandler<ReleaseCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(ReleaseCommand message, CancellationToken cancellation)
    {
        string run = message.Run;
        executionStore.ReleaseDispatch(run);
        sessionCheckouts.ReleaseIfIdle(reader.Read(new(run)).Root);
        return Result<int>.Success(0);
    }
}
