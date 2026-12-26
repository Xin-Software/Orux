using Orux.Core;

namespace Orux.Application.RunCommands;

internal sealed record ReceiveEventCommand(
    string Id,
    string Run,
    string Value,
    string Digest)
    : ICommand<int>;

internal sealed class ReceiveEventHandler(
    ExecutionTables executionTables,
    LedgerStorage writer,
    EventIngressStore ledger)
    : ICommandHandler<ReceiveEventCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(ReceiveEventCommand message, CancellationToken cancellation)
    {
        string run = message.Run;
        if (executionTables.Inbox.ReadReceiveEvent(message.Id) is string previous)
        {
            if (message.Digest != previous)
                throw new ApiError(409, "event_conflict");
            return Result<int>.Success(0);
        }
        string? state = executionTables.Runs.ReadReceiveEvent(run) as string;
        if (state == null)
            throw new ApiError(404, "unknown_event_target");
        if (state is not ("queued" or "running" or "suspended")
            || executionTables.Inbox.GetEventByRun(run) != null)
            throw new ApiError(409, "event_target_closed");
        executionTables.Inbox.InsertReceiveEvent(message.Id, run, message.Value, message.Digest);
        writer.Changed(run);
        if (state == "suspended")
            ledger.Runs.Change(run, "resuming");
        return Result<int>.Success(0);
    }
}
