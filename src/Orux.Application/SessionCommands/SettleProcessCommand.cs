using static Orux.Application.ToolExecution.ToolOperations;
using Orux.Core;

namespace Orux.Application.SessionCommands;

internal sealed record SettleProcessCommand(
    string Run,
    string Call,
    EnvironmentAccess Access,
    int? ExitCode,
    string? Error)
    : ICommand<int>;

internal sealed class SettleProcessHandler(IDispatchStore dispatchStore)
    : ISyncCommandHandler<SettleProcessCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(SettleProcessCommand message, CancellationToken cancellation)
    {
        EnvironmentAccess access = message.Access;
        if (
            !dispatchStore.HasUnsettledCall(message.Run, message.Call)
        )
            throw new InvalidOperationException("invalid_process_receipt");
        return Result<int>.Success(dispatchStore.SettleProcess(
                   message.Call,
                   access.Environment,
                   access.Workspace,
                   AccessMode(access),
                   message.ExitCode,
                   message.Error));
    }
}
