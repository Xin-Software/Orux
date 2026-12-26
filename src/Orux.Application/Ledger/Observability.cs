namespace Orux.Application.Ledger;

internal sealed partial class LedgerExecutionRecords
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
        string? title = null) => _ = writer.Commands.Send<RecordActivityCommand, int>(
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
                title)).Value;

    internal static string ActivityStatus(string type) =>
        type switch
        {
            "activity.started" => "running",
            "activity.failed" => "faulted",
            "activity.cancelled" => "cancelled",
            "activity.waiting" => "suspended",
            _ => "completed"
        };

    internal void ChargeActivation(string run)
    {
        if (Calls.TreeActivityCharges(run) >= Limits.Activities)
            throw new InvalidOperationException("activity_limit");
        writer.Execution.Runs.ChargeActivation(run);
    }
}
