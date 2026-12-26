using static Orux.Persistence.Sqlite.SqliteExecutionRecords;
using Orux.Application;
using static Orux.Persistence.Sqlite.SqliteRunLifecycle;

namespace Orux.Persistence.Sqlite;

internal sealed partial class SqliteExecutionRecords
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

internal sealed record RecordActivityCommand(
    string Run,
    string Activity,
    string Occurrence,
    string Type,
    double? DurationMs,
    string? OwnerOccurrence,
    string? OwnerActivity,
    string? Phase,
    bool Authored,
    string? Title)
    : ICommand<int>;

internal sealed class RecordActivityHandler(
    SqliteWriteContext writer,
    SqliteExecutionRecords ledger)
    : CommandHandler<RecordActivityCommand, int>
{
    /// <inheritdoc />
    protected override int Execute(RecordActivityCommand message)
    {
        string run = message.Run;
        string type = message.Type;
        double? durationMs = message.DurationMs;
        string? ownerOccurrence = message.OwnerOccurrence;
        if (type == "activity.started")
            ledger.ChargeActivation(run);
        string status = ActivityStatus(type);
        string now = Now();
        if (message.Authored && ownerOccurrence == null)
        {
            writer.Execution.ActivityOccurrences.InsertRecordActivity(
                run,
                message.Occurrence,
                message.Activity,
                now,
                status,
                status is "running" or "suspended" ? null : now,
                durationMs ?? 0,
                type == "activity.started" ? 1 : 0,
                message.Title);
        }
        else if (ownerOccurrence != null && message.OwnerActivity != null &&
            message.Phase is "dispatch" or "background" or "delivery")
        {
            writer.Execution.ActivityOccurrences.UpdateRecordActivity(
                run,
                ownerOccurrence,
                now,
                "$." + message.Phase,
                System.Text.Json.JsonSerializer.Serialize(
                    new { status, observedAt = now, durationMs }));
        }
        writer.Changed(run);
        return 0;
    }
}
