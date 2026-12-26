using static Orux.Application.Ledger.LedgerToolOperations;
using Orux.Core;

namespace Orux.Application.SessionCommands;

internal sealed record SettleProcessCommand(
    string Run,
    string Call,
    EnvironmentAccess Access,
    int? ExitCode,
    string? Error)
    : ICommand<int>;

internal sealed class SettleProcessHandler(DispatchTables dispatchTables)
    : ICommandHandler<SettleProcessCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(SettleProcessCommand message, CancellationToken cancellation)
    {
        EnvironmentAccess access = message.Access;
        if (
            dispatchTables.LocalCalls.ReadSettleProcess(message.Run, message.Call) == null
        )
            throw new InvalidOperationException("invalid_process_receipt");
        return Result<int>.Success(dispatchTables.ProcessResults.InsertSettleProcess(
                   message.Call,
                   access.Environment,
                   access.Workspace,
                   AccessMode(access),
                   message.ExitCode,
                   message.Error));
    }
}
