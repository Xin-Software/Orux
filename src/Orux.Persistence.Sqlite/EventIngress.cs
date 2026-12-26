using Orux.Core;
using static Orux.Persistence.Sqlite.RunCommands;

namespace Orux.Persistence.Sqlite;

internal sealed partial class EventCommands
{
    /// <summary>Records a callback and makes the delegated run due for dispatch.</summary>
    public void WakeExternal(string id, string run, string digest) => writer.Write(
        () =>
        {
            if (writer.Dispatch.Callbacks.ReadWakeExternal(id) is string old)
            {
                if (digest != old)
                    throw new ApiError(409, "event_conflict");
                return 0;
            }
            if (writer.Execution.Runs.GetWorkflowById(run) as string != "delegate")
                throw new ApiError(404, "unknown_event_target");
            if (Convert.ToInt64(
                writer.Dispatch.Callbacks.CountRun(run)) >= 128)
                throw new ApiError(429, "callback_capacity");
            writer.Dispatch.Callbacks.InsertWakeExternal(id, run, digest);
            writer.Dispatch.External.UpdateExternalDecisionOutcome(run, Now());
            writer.Changed(run);
            return 0;
        });

    /// <summary>Records an incoming event and resumes its target run if suspended.</summary>
    public void ReceiveEvent(string id, string run, string value, string digest) => writer.Write(
        () =>
        {
            if (writer.Execution.Inbox.ReadReceiveEvent(id) is string previous)
            {
                if (digest != previous)
                    throw new ApiError(409, "event_conflict");
                return 0;
            }
            string? state = writer.Execution.Runs.ReadReceiveEvent(run) as string;
            if (state == null)
                throw new ApiError(404, "unknown_event_target");
            if (state is not ("queued" or "running" or "suspended")
                || writer.Execution.Inbox.GetEventByRun(run) != null)
                throw new ApiError(409, "event_target_closed");
            writer.Execution.Inbox.InsertReceiveEvent(id, run, value, digest);
            writer.Changed(run);
            if (state == "suspended")
                Runs.Change(run, "resuming");
            return 0;
        });

    /// <summary>Indicates whether an event receipt exists for the run.</summary>
    public bool HasEventReceipt(string run)
    {
        lock (writer.Sync)
            return writer.Execution.Inbox.GetEventByRun(run) != null;
    }

    /// <summary>Returns the stored event value for the run.</summary>
    public string EventValue(string run)
    {
        lock (writer.Sync)
            return writer.Execution.Inbox.GetValueByRun(run) as string
                ?? throw new InvalidOperationException("Missing event receipt");
    }
}
