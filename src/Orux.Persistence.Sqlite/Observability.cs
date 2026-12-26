using static Orux.Persistence.Sqlite.RunCommands;

namespace Orux.Persistence.Sqlite;

internal sealed partial class ExecutionQueries
{
    /// <summary>Records an activity lifecycle event and its execution charges.</summary>
    public void RecordActivity(
        string run,
        string activity,
        string occurrence,
        string type,
        double? durationMs = null,
        string? ownerOccurrence = null,
        string? ownerActivity = null,
        string? phase = null,
        bool authored = true,
        string? title = null) => writer.Write(
            () =>
    {
        if (type == "activity.started")
            ChargeActivation(run);
        string status = ActivityStatus(type);
        string now = Now();
        if (authored && ownerOccurrence == null)
        {
            writer.Execution.ActivityOccurrences.InsertRecordActivity(
                run,
                occurrence,
                activity,
                now,
                status,
                status is "running" or "suspended" ? null : now,
                durationMs ?? 0,
                type == "activity.started" ? 1 : 0,
                title);
        }
        else if (ownerOccurrence != null && ownerActivity != null &&
            phase is "dispatch" or "background" or "delivery")
        {
            writer.Execution.ActivityOccurrences.UpdateRecordActivity(
                run,
                ownerOccurrence,
                now,
                "$." + phase,
                System.Text.Json.JsonSerializer.Serialize(
                    new { status, observedAt = now, durationMs }));
        }
        writer.Changed(run);
        return 0;
    });

    private static string ActivityStatus(string type) =>
        type switch
        {
            "activity.started" => "running",
            "activity.failed" => "faulted",
            "activity.cancelled" => "cancelled",
            "activity.waiting" => "suspended",
            _ => "completed"
        };

    private void ChargeActivation(string run)
    {
        if (Calls.TreeActivityCharges(run) >= Limits.Activities)
            throw new InvalidOperationException("activity_limit");
        writer.Execution.Runs.ChargeActivation(run);
    }
}
