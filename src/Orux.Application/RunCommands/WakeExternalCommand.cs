using Orux.Core;
using static Orux.Application.Ledger.LedgerRunLifecycle;

namespace Orux.Application.RunCommands;

internal sealed record WakeExternalCommand(
    string Id,
    string Run,
    string Digest)
    : ICommand<int>;

internal sealed class WakeExternalHandler(
    DispatchTables dispatchTables,
    ExecutionTables executionTables,
    LedgerStorage writer)
    : ICommandHandler<WakeExternalCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(WakeExternalCommand message, CancellationToken cancellation)
    {
        string run = message.Run;
        if (dispatchTables.Callbacks.ReadWakeExternal(message.Id) is string old)
        {
            if (message.Digest != old)
                throw new ApiError(409, "event_conflict");
            return Result<int>.Success(0);
        }
        if (executionTables.Runs.GetWorkflowById(run) as string != "delegate")
            throw new ApiError(404, "unknown_event_target");
        if (Convert.ToInt64(
            dispatchTables.Callbacks.CountRun(run)) >= 128)
            throw new ApiError(429, "callback_capacity");
        dispatchTables.Callbacks.InsertWakeExternal(message.Id, run, message.Digest);
        dispatchTables.External.UpdateExternalDecisionOutcome(run, Now());
        writer.Changed(run);
        return Result<int>.Success(0);
    }
}
