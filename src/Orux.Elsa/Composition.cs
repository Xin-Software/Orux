using Orux.Core;
using Elsa.Workflows;
using Elsa.Workflows.Attributes;
using Elsa.Workflows.Models;

namespace Orux.Workflows;

/// <summary>Provides execution identifiers for workflow activities.</summary>
public static class ExecutionIdentity
{
    /// <summary>Gets the run identifier owned by the activity’s workflow instance.</summary>
    public static string ExecutionRunId(this ActivityExecutionContext context) =>
        context.WorkflowExecutionContext.Id;
}

/// <summary>Dispatches a callable workflow and resumes when its receipt arrives.</summary>
[Activity("Orux")]
public sealed class CallWorkflow : WorkflowBlock
{
    /// <summary>Dispatches the callable bound to the current workflow row.</summary>
    protected override ValueTask<bool> Defer(
        ActivityExecutionContext context,
        WorkflowRow row,
        string input
    )
    {
        return BeginCall(context, row.Tools!.Single(), input, ResumeCall);
    }

    /// <summary>Starts the named child workflow and registers a resumption bookmark.</summary>
    public static ValueTask<bool> BeginCall(
        ActivityExecutionContext context,
        string binding,
        string input,
        Elsa.Workflows.ExecuteActivityDelegate resume,
        bool tool = false
    )
    {
        string bookmark = WorkflowCall.WaitId(context.ExecutionRunId(), context.Id);
        context
            .GetRequiredService<IWorkflowInvocations>()
            .BeginCalls(
                context.ExecutionRunId(),
                context.Id,
                bookmark,
                [new("direct", binding, input)],
                tool
            );
        context.CreateBookmark(
            new CreateBookmarkArgs { BookmarkId = bookmark, Callback = resume }
        );
        return ValueTask.FromResult(true);
    }

    private async ValueTask ResumeCall(ActivityExecutionContext context)
    {
        IWorkflowInvocations calls = context.GetRequiredService<IWorkflowInvocations>();
        Invocation receipt = calls.Consume(context.ExecutionRunId(), context.Id).Single();
        if (receipt.Operational is { } operation)
        {
            if (receipt.State is not ("failed" or "cancelled") || receipt.InvalidOutput)
                throw new InvalidDataException("Invalid operational receipt.");
            await Propagate(context, Row(context), operation);
            return;
        }
        if (receipt.State == "completed")
        {
            WorkflowRow row = Row(context);
            Catalog catalog = context.GetRequiredService<Catalog>();
            if (!catalog.TryCallable(receipt.Binding, out CallableWorkflow? target))
                throw new InvalidDataException("callable_unavailable");
            string outcome = WorkflowOutcome.PortId(
                row.Id,
                receipt.Outcome ?? throw new InvalidDataException("missing_callable_outcome")
            );
            await ResumeChecked(
                context,
                row,
                () => Follow(context, row, receipt.Output!, [outcome])
            );
        }
        else
            await Fail(context, Row(context), "child_" + receipt.State);
    }
}

/// <summary>Continues with an acceptance receipt for an independent workflow.</summary>
[Activity("Orux")]
public sealed class DelegateWorkflow : WorkflowBlock
{
    /// <inheritdoc/>
    protected override async ValueTask<bool> Defer(
        ActivityExecutionContext context,
        WorkflowRow row,
        string input
    )
    {
        IWorkflowInvocations calls = context.GetRequiredService<IWorkflowInvocations>();
        string run = context.ExecutionRunId();
        calls.BeginCalls(
            run,
            context.Id,
            WorkflowCall.WaitId(run, context.Id),
            [new("direct", row.Tools!.Single(), input)]
        );
        Invocation receipt = calls.Consume(run, context.Id).Single();
        await Follow(context, row, receipt.Output!, ["done"]);
        return true;
    }
}
