using System.Diagnostics;
using Orux.Core;

namespace Orux.Workflows;

internal static class ActivityEvidence
{
    internal static async ValueTask Invoke(
        ActivityExecutionContext context,
        ExecuteActivityDelegate next
    )
    {
            Catalog catalog = context.GetRequiredService<Catalog>();
            string run = context.ExecutionRunId();
            IExecutionRecords store = context.GetRequiredService<IExecutionRecords>();
            string activity = context.Activity.Id;
            string occurrence = context.Id;
            ActivityExecutionContext? operationOwner = context.Activity is AsyncOperationBlock
                ? context.ParentActivityExecutionContext
                : null;
            string? phase = operationOwner == null ? null : "background";
            void Record(string type, double? duration = null) => store.RecordActivity(
                run,
                activity,
                occurrence,
                type,
                duration,
                operationOwner?.Id,
                operationOwner?.Activity.Id,
                phase,
                context.Activity is WorkflowBlock
            );
            (string Run, string Block, string Visit)? previous = catalog.CurrentBlock.Value;
            if (context.Activity is WorkflowBlock)
                catalog.CurrentBlock.Value = (run, OwnerId(context), occurrence);
            Record("activity.started");
            using System.Diagnostics.Activity? span =
                Observability.Source.StartActivity("workflow.activity");
            span?.SetTag("orux.activity.id", activity);
            long started = Stopwatch.GetTimestamp();
            try
            {
                await next(context);
                Record(Result(context), Stopwatch.GetElapsedTime(started).TotalMilliseconds);
            }
            catch
            {
                Record("activity.failed", Stopwatch.GetElapsedTime(started).TotalMilliseconds);
                throw;
            }
            finally
            {
                catalog.CurrentBlock.Value = previous;
                Observability.Durations.Record(Stopwatch.GetElapsedTime(started).TotalMilliseconds);
            }
    }

    private static string OwnerId(ActivityExecutionContext context) =>
        context.Activity is LoopIterationBlock
            ? LoopIterationBlock.Owner(context).Activity.Id
            : context.Activity.Id;

    private static string Result(ActivityExecutionContext context) =>
        context.Status.ToString() switch
        {
            "Faulted" => "activity.failed",
            "Completed" when context.GetProperty<string>("operationalCase")
                is { } operational => "activity.operational_" + operational,
            "Completed" => "activity.completed",
            "Canceled" or "Cancelled" => "activity.cancelled",
            _ => "activity.waiting"
        };
}
