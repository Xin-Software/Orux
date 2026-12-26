using Orux.Application;
using Orux.Core;
using static Orux.Persistence.Sqlite.SqliteRunLifecycle;

namespace Orux.Persistence.Sqlite;

internal sealed partial class EventIngressStore
{
    /// <summary>Records a callback and makes the delegated run due for dispatch.</summary>
    public void WakeExternal(string id, string run, string digest) =>
        _ = writer.Commands.Send<WakeExternalCommand, int>(
            new WakeExternalCommand(id, run, digest)).Value;

    /// <summary>Records an incoming event and resumes its target run if suspended.</summary>
    public void ReceiveEvent(string id, string run, string value, string digest) =>
        _ = writer.Commands.Send<ReceiveEventCommand, int>(
            new ReceiveEventCommand(id, run, value, digest)).Value;

    /// <summary>Indicates whether an event receipt exists for the run.</summary>
    public bool HasEventReceipt(string run) =>
        writer.Queries.Get<HasEventReceiptQuery, bool>(
            new HasEventReceiptQuery(run)).Value;

    /// <summary>Returns the stored event value for the run.</summary>
    public string EventValue(string run) =>
        writer.Queries.Get<EventValueQuery, string>(
            new EventValueQuery(run)).Value;
}

internal sealed record WakeExternalCommand(
    string Id,
    string Run,
    string Digest)
    : ICommand<int>;

internal sealed class WakeExternalHandler(SqliteWriteContext writer)
    : CommandHandler<WakeExternalCommand, int>
{
    /// <inheritdoc />
    protected override int Execute(WakeExternalCommand message)
    {
        string run = message.Run;
        if (writer.Dispatch.Callbacks.ReadWakeExternal(message.Id) is string old)
        {
            if (message.Digest != old)
                throw new ApiError(409, "event_conflict");
            return 0;
        }
        if (writer.Execution.Runs.GetWorkflowById(run) as string != "delegate")
            throw new ApiError(404, "unknown_event_target");
        if (Convert.ToInt64(
            writer.Dispatch.Callbacks.CountRun(run)) >= 128)
            throw new ApiError(429, "callback_capacity");
        writer.Dispatch.Callbacks.InsertWakeExternal(message.Id, run, message.Digest);
        writer.Dispatch.External.UpdateExternalDecisionOutcome(run, Now());
        writer.Changed(run);
        return 0;
    }
}

internal sealed record ReceiveEventCommand(
    string Id,
    string Run,
    string Value,
    string Digest)
    : ICommand<int>;

internal sealed class ReceiveEventHandler(
    SqliteWriteContext writer,
    EventIngressStore ledger)
    : CommandHandler<ReceiveEventCommand, int>
{
    /// <inheritdoc />
    protected override int Execute(ReceiveEventCommand message)
    {
        string run = message.Run;
        if (writer.Execution.Inbox.ReadReceiveEvent(message.Id) is string previous)
        {
            if (message.Digest != previous)
                throw new ApiError(409, "event_conflict");
            return 0;
        }
        string? state = writer.Execution.Runs.ReadReceiveEvent(run) as string;
        if (state == null)
            throw new ApiError(404, "unknown_event_target");
        if (state is not ("queued" or "running" or "suspended")
            || writer.Execution.Inbox.GetEventByRun(run) != null)
            throw new ApiError(409, "event_target_closed");
        writer.Execution.Inbox.InsertReceiveEvent(message.Id, run, message.Value, message.Digest);
        writer.Changed(run);
        if (state == "suspended")
            ledger.Runs.Change(run, "resuming");
        return 0;
    }
}

internal sealed record HasEventReceiptQuery(string Run)
    : IQuery<bool>;

internal sealed class HasEventReceiptHandler(SqliteWriteContext writer)
    : QueryHandler<HasEventReceiptQuery, bool>
{
    /// <inheritdoc />
    protected override bool Execute(HasEventReceiptQuery message)
    {
        string run = message.Run;
        lock (writer.Sync)
            return writer.Execution.Inbox.GetEventByRun(run) != null;
    }
}

internal sealed record EventValueQuery(string Run)
    : IQuery<string>;

internal sealed class EventValueHandler(SqliteWriteContext writer)
    : QueryHandler<EventValueQuery, string>
{
    /// <inheritdoc />
    protected override string Execute(EventValueQuery message)
    {
        string run = message.Run;
        lock (writer.Sync)
            return writer.Execution.Inbox.GetValueByRun(run) as string
                ?? throw new InvalidOperationException("Missing event receipt");
    }
}
