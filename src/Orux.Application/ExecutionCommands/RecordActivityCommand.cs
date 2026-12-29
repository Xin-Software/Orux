using static Orux.Application.Ledger.LedgerExecutionRecords;
using static Orux.Application.Ledger.LedgerRunLifecycle;

namespace Orux.Application.ExecutionCommands;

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
    IExecutionStore executionStore,
    IExecutionChanges changes,
    LedgerExecutionRecords ledger)
    : ISyncCommandHandler<RecordActivityCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(RecordActivityCommand message, CancellationToken cancellation)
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
            executionStore.StartActivity(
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
            executionStore.FinishActivity(
                run,
                ownerOccurrence,
                now,
                "$." + message.Phase,
                System.Text.Json.JsonSerializer.Serialize(
                    new { status, observedAt = now, durationMs }));
        }
        changes.Changed(run);
        return Result<int>.Success(0);
    }
}
