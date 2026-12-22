using System.Text.Json;
using Elsa.Workflows;
using Elsa.Workflows.Models;
using Microsoft.Extensions.AI;
using Orux.Core;
using Orux.Workflows;

namespace Orux.AI;

// Native owner turns publish Context. Detached operations return individual receipts;
// neither MAF sessions nor function-invocation middleware own a second history.
/// <summary>Runs a custom model turn using the owning workflow context.</summary>
public abstract partial class CustomModelActivity : DynamicModuleActivity
{
    private sealed record ResponseReceipt(JsonElement Context, string? FinishReason);

    /// <inheritdoc />
    protected override async ValueTask<bool> Defer(
        ActivityExecutionContext c,
        WorkflowRow row,
        string input
    )
    {
        JsonElement initial = JsonSerializer.Deserialize<JsonElement>(input);
        if (ModelTools.Shell(c, row) != null && c.GetServices<IEnvironmentFiles>().Any())
            initial = await BrainContext.Inherit(c, initial);
        WorkflowValues.WorkingContext(c, row.Id, initial);
        c.SetProperty("customRound", 0);
        c.SetProperty("contextRecorded", false);
        await BeforeRequest(c);
        return true;
    }

    /// <inheritdoc />
    public override ValueTask<(string Output, string Outcome)> InvokeAsync(
        ActivityExecutionContext context,
        string input
    ) =>
        throw new InvalidOperationException("Custom execution requires native owner turns.");

    private async ValueTask BeforeRequest(ActivityExecutionContext c)
    {
        WorkflowRow row = Row(c);
        if (row.ContextWorkflow is { } manager)
        {
            Catalog catalog = c.GetRequiredService<Catalog>();
            if (manager.Revision != catalog.ToolRevision(manager.Binding))
                throw new InvalidDataException("context_workflow_revision_changed");
            if (BrainContext.PassThrough(c, catalog, manager))
            {
                await Request(c);
                return;
            }
            int round = c.GetProperty<int>("customRound");
            string bookmark = WorkflowCall.WaitId(c.ExecutionRunId(), c.Id, round * 1024);
            string context = WorkflowValues.WorkingContext(c, row.Id).GetRawText();
            c.GetRequiredService<IWorkflowInvocations>().BeginCalls(
                c.ExecutionRunId(),
                c.Id,
                bookmark,
                [new("context/" + round, manager.Binding, context)]
            );
            c.CreateBookmark(
                new CreateBookmarkArgs { BookmarkId = bookmark, Callback = ResumeContext }
            );
            return;
        }
        await Request(c);
    }

    private async ValueTask ResumeContext(ActivityExecutionContext c)
    {
        WorkflowRow row = Row(c);
        Invocation receipt = c.GetRequiredService<IWorkflowInvocations>()
            .Consume(c.ExecutionRunId(), c.Id).Single();
        if (receipt.Operational is { } operation)
        {
            if (receipt.InvalidOutput || receipt.State is not ("failed" or "cancelled"))
                throw new InvalidDataException("context_receipt_integrity");
            await Propagate(c, row, operation);
            return;
        }
        if (receipt.InvalidOutput || receipt.State is "uncertain" or "interrupted")
            throw new InvalidDataException("context_receipt_integrity");
        if (receipt.State != "completed")
            throw new InvalidDataException("context_management_execution_terminated");
        if (receipt.Outcome != row.ContextWorkflow!.Outcome)
        {
            await Fail(c, row, "context_management_unsuccessful");
            return;
        }
        await ResumeChecked(
            c,
            row,
            async () =>
            {
                // Replacement, not append. The old Context has no independent session copy.
                JsonElement context = JsonSerializer.Deserialize<JsonElement>(receipt.Output!);
                WorkflowValues.WorkingContext(c, row.Id, context);
                await Request(c);
            }
        );
    }

    private async ValueTask Request(ActivityExecutionContext c)
    {
        WorkflowRow row = Row(c);
        JsonElement current = WorkflowValues.WorkingContext(c, row.Id);
        ContextContract.Validate(current, allowPendingCalls: false, policy: Capacity.Current);
        c.SetProperty("customPhase", "model");
        await StartOperation(c, row, current.GetRawText());
    }

    internal override async ValueTask CompleteOperation(
        ActivityExecutionContext c,
        OperationOutput output
    )
    {
        WorkflowRow row = Row(c);
        if (output.Outcome == "$custom-tool")
        {
            FunctionCallContent call = CurrentCall(c);
            var result = new FunctionResultContent(
                call.CallId,
                JsonSerializer.Deserialize<JsonElement>(output.Value)
            );
            Append(c, [new(ChatRole.Tool, [result])]);
            c.SetProperty("customToolIndex", c.GetProperty<int>("customToolIndex") + 1);
            await ExecuteNextTool(c);
            return;
        }
        if (output.Outcome != "$custom-model")
            throw new InvalidDataException("invalid_custom_receipt");
        ResponseReceipt receipt =
            JsonSerializer.Deserialize<ResponseReceipt>(output.Value, WorkflowDesign.Json)!;
        IReadOnlyList<ChatMessage> response =
            ContextMessages.Read(receipt.Context, forRequest: false);
        if (c.GetRequiredService<IResourceUse>() is IBrainGuidance guidance
            && guidance.InstructionsFor(c.ExecutionRunId()) != null)
            BrainContext.Correlate(WorkflowValues.WorkingContext(c, row.Id), response);
        Append(c, response);
        FunctionCallContent[] calls =
            response.SelectMany(m => m.Contents).OfType<FunctionCallContent>().ToArray();
        if (row.Kind == "Custom Inference" || calls.Length == 0)
        {
            string result = JsonSerializer.Serialize(
                new
                {
                    context = WorkflowValues.WorkingContext(c, row.Id),
                    response = new
                    {
                        messages = receipt.Context.GetProperty("messages"),
                        text = string.Concat(response.Select(m => m.Text)),
                        finishReason = receipt.FinishReason
                    }
                }
            );
            await Follow(c, row, result, ["done"]);
            return;
        }
        // Check the entire batch before admitting even its first effect.
        Catalog catalog = c.GetRequiredService<Catalog>();
        var callableNames = (row.Tools ?? [])
            .Select(
                binding =>
                    catalog.TryCallable(binding, out CallableWorkflow? target) ? target.Name : null
            )
            .ToHashSet();
        foreach (FunctionCallContent call in calls)
            Capacity.Check(
                "tool arguments",
                Capacity.Size(JsonSerializer.SerializeToElement(call.Arguments)),
                callableNames.Contains(call.Name)
                    ? Capacity.Current.EnvelopeBytes
                    : Capacity.ToolArgumentBytes
            );
        // Only this settled, newly received response establishes actionable calls.
        // Historical calls in author-supplied Context are never scanned for execution.
        c.SetProperty("customCalls", JsonSerializer.Serialize(calls, WorkflowDesign.Json));
        c.SetProperty("customToolIndex", 0);
        await ExecuteNextTool(c);
    }

    private void Append(ActivityExecutionContext c, IEnumerable<ChatMessage> messages)
    {
        WorkflowRow row = Row(c);
        JsonElement prior = WorkflowValues.WorkingContext(c, row.Id);
        WorkflowValues.WorkingContext(c, row.Id, ContextMessages.Append(prior, messages));
    }

}

/// <summary>Runs a custom model inference turn.</summary>
[Elsa.Workflows.Attributes.Activity("Orux")]
public sealed class CustomInference : CustomModelActivity;

/// <summary>Runs custom model turns with tool execution.</summary>
[Elsa.Workflows.Attributes.Activity("Orux")]
public sealed class CustomAgent : CustomModelActivity;
