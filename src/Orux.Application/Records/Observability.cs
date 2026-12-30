namespace Orux.Application.Records;

internal sealed partial class ExecutionRecords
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
        string? title = null) => _ = commands.Send<RecordActivityCommand, int>(
            new RecordActivityCommand(
                run,
                activity,
                occurrence,
                type,
                durationMs,
                ownerOccurrence,
                ownerActivity,
                phase,
                authored,
                title)).Require();

    internal static string ActivityStatus(string type) =>
        type switch
        {
            "activity.started" => "running",
            "activity.failed" => "faulted",
            "activity.cancelled" => "cancelled",
            "activity.waiting" => "suspended",
            _ => "completed"
        };
}
