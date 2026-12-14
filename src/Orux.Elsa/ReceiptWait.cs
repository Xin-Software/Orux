using System.Text.Json;
using Elsa.Workflows;
using Elsa.Workflows.Attributes;
using Elsa.Workflows.Models;
using Orux.Core;

namespace Orux.Workflows;

// The integration inbox retains receipts. Elsa owns the waiting bookmark.
/// <summary>Suspends a workflow activity until a durable integration receipt is ready.</summary>
public abstract class ReceiptWait : WorkflowBlock
{
    /// <summary>The Elsa bookmark name used for integration receipts.</summary>
    public const string BookmarkName = "Orux.IntegrationReceipt";
    /// <summary>Gets the registered source of the integration receipt.</summary>
    protected abstract string Source { get; }

    /// <summary>Validates the receipt source and registers the waiting bookmark.</summary>
    protected override ValueTask<bool> Defer(
        ActivityExecutionContext context,
        WorkflowRow row,
        string input
    )
    {
        _ = context.GetServices<ResumeInput>().Single(s => s.Workflow == Source);
        context.CreateBookmark(
            new CreateBookmarkArgs { BookmarkName = BookmarkName, Callback = ResumeReceipt }
        );
        return ValueTask.FromResult(true);
    }

    private async ValueTask ResumeReceipt(ActivityExecutionContext context)
    {
        ResumeInput source = context.GetServices<ResumeInput>().Single(s => s.Workflow == Source);
        if (!source.Ready(context.ExecutionRunId()))
            throw new InvalidOperationException("Missing durable integration receipt.");

        await Follow(
            context,
            Row(context),
            JsonSerializer.Serialize(source.Read(context.ExecutionRunId())),
            ["done"]
        );
    }
}

/// <summary>Waits for a durable event receipt.</summary>
[Activity("Orux")]
public sealed class WaitForEvent : ReceiptWait
{
    /// <inheritdoc />
    protected override string Source => "wait-event";
}
