using Orux.Core;
using static Orux.Application.RunManagement.RunDispatch;

namespace Orux.Application.RunCommands;

internal sealed record WakeExternalCommand(
    string Id,
    string Run,
    string Digest)
    : ICommand<int>;

internal sealed class WakeExternalHandler(
    IDispatchStore dispatchStore,
    IExecutionStore executionStore,
    IExecutionChanges changes)
    : ISyncCommandHandler<WakeExternalCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(WakeExternalCommand message, CancellationToken cancellation)
    {
        string run = message.Run;
        if (dispatchStore.ReadWakeExternal(message.Id) is string old)
        {
            if (message.Digest != old)
                throw new ApiError(409, "event_conflict");
            return Result<int>.Success(0);
        }
        if (executionStore.GetWorkflowById(run) != "delegate")
            throw new ApiError(404, "unknown_event_target");
        if (Convert.ToInt64(
            dispatchStore.CountRunCallbacks(run)) >= 128)
            throw new ApiError(429, "callback_capacity");
        dispatchStore.WakeExternal(message.Id, run, message.Digest);
        dispatchStore.ScheduleDecisionPoll(run, Now());
        changes.Changed(run);
        return Result<int>.Success(0);
    }
}
