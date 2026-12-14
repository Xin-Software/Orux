using System.Diagnostics;
using Elsa.Workflows;
using Orux.Core;

namespace Orux.Workflows;

/// <summary>Records tracing and execution evidence for workflow activity visits.</summary>
/// <param name="catalog">The catalog that tracks the current activity visit.</param>
public sealed class ActivityEvidence(Catalog catalog) : IActivityExecutionPipelineContributor
{
    /// <summary>Gets the execution pipeline contributor order.</summary>
    public int Order => int.MaxValue;

    /// <summary>Installs the activity evidence middleware.</summary>
    public void Configure(IActivityExecutionPipelineBuilder pipeline) => pipeline.Insert(
        0,
        next => async context =>
        {
            MarkResumed(context);
            string run = context.ExecutionRunId();
            IExecutionRecords store = context.GetRequiredService<IExecutionRecords>();
            string activity = context.Activity.Id;
            string occurrence = context.Id;
            ActivityExecutionContext? operationOwner = context.Activity is AsyncOperationBlock
                ? context.ParentActivityExecutionContext
                : null;
            string? phase = operationOwner == null ? null : Phase(context);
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
    );
    private static string OwnerId(ActivityExecutionContext context) =>
        context.Activity is LoopIterationBlock
            ? LoopIterationBlock.Owner(context).Activity.Id
            : context.Activity.Id;

    private static void MarkResumed(ActivityExecutionContext context)
    {
        if (context.Activity is AsyncOperationBlock
            && !context.GetIsBackgroundExecution()
            && context.WorkflowExecutionContext.ExecuteDelegate != null)
        {
            context.WorkflowExecutionContext.TransientProperties["Orux:OperationResumed"] =
                true;
        }
    }

    private static string Phase(ActivityExecutionContext context)
    {
        if (context.GetIsBackgroundExecution())
            return "background";
        return context.WorkflowExecutionContext.ExecuteDelegate != null ? "delivery" : "dispatch";
    }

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
