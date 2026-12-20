using Orux.Core;
using Orux.Workflows;
using System.Text.Json;
using Elsa.Extensions;
using Elsa.Workflows;
using Microsoft.Extensions.AI;

namespace Orux.AI;

public abstract partial class CallableModelActivity
{
    private async ValueTask ResumeTools(ActivityExecutionContext c)
    {
        WorkflowRow row = Row(c);
        IWorkflowInvocations calls = c.GetRequiredService<IWorkflowInvocations>();
        IReadOnlyList<Invocation> receipts = calls.Consume(c.ExecutionRunId(), c.Id);
        if (row.Kind == "Intelligent Dispatch"
            && receipts is [var operationalReceipt]
            && operationalReceipt.Operational is { } operation)
        {
            if (operationalReceipt.State is not ("failed" or "cancelled")
                || operationalReceipt.InvalidOutput)
                throw new InvalidDataException("Invalid operational receipt.");
            await Propagate(c, row, operation);
            return;
        }
        CheckIntegrity(receipts);
        try
        {
            CheckExecution(row, receipts);
            if (row.Kind == "Intelligent Dispatch")
            {
                await CompleteDispatch(c, row, receipts);
                return;
            }
            List<AIContent> content = receipts.Select(r => Result(c, r)).ToList();
            await Turn(c, row, [new(ChatRole.Tool, content)], c.GetProperty<int>("callRound") + 1);
        }
        catch (Exception e)
            when (KnownOperational(e)
                && !OperationTokens.Token(c).IsCancellationRequested
            )
        {
            await Fail(
                c,
                row,
                e.GetType().Name,
                e.Data.Contains("orux.value") ? "contract_invalid" : "activity_failed",
                e.Data["orux.diagnostic"] as string
            );
        }
    }

    private static void CheckIntegrity(IReadOnlyList<Invocation> receipts)
    {
        if (receipts.Count == 0 || receipts.Any(
            r => r.InvalidOutput
                || r.State is "uncertain" or "interrupted"
                || r.Operational != null && r.State is not ("failed" or "cancelled")
        ))
            throw new InvalidDataException("workflow_tool_integrity_failure");
    }

    private static void CheckExecution(WorkflowRow row, IReadOnlyList<Invocation> receipts)
    {
        if (receipts.Any(r => r.State != "completed" && r.Operational == null))
            throw new InvalidDataException("workflow_tool_execution_terminated");
        foreach (Invocation r in receipts)
        {
            if (r.State == "completed")
                continue;
            bool recoverable = r.State == "failed"
                || r.State == "cancelled" && r.Operational != null;
            if (row.Kind != "Managed Agent" || !recoverable)
                throw new InvalidDataException("workflow_tool_failed");
        }
    }

    private static async ValueTask CompleteDispatch(
        ActivityExecutionContext c,
        WorkflowRow row,
        IReadOnlyList<Invocation> receipts
    )
    {
        Catalog catalog = c.GetRequiredService<Catalog>();
        if (receipts is not [var receipt]
            || !catalog.TryCallable(receipt.Binding, out CallableWorkflow? target))
            throw new InvalidDataException("invalid_inference_receipt");
        JsonElement value = JsonSerializer.SerializeToElement(
            target.DecodeResult(receipt.Outcome, receipt.Output!)
        );
        string assignment = row.ToolAssignmentIds?.GetValueOrDefault(receipt.Binding)
            ?? throw new InvalidDataException("unknown_callable_assignment");
        string outcome = receipt.Outcome
            ?? throw new InvalidDataException("missing_callable_outcome");
        await Follow(c, row, value.GetRawText(), [WorkflowOutcome.PortId(assignment, outcome)]);
    }

    private static AIContent Result(ActivityExecutionContext c, Invocation receipt)
    {
        string id = ProviderCallId(receipt);
        if (receipt.Child == receipt.Root)
            return new FunctionResultContent(
                id,
                JsonSerializer.Deserialize<JsonElement>(receipt.Output!)
            );
        if (receipt.Operational is { } operation)
            return new FunctionResultContent(id, ModelOperation(operation));
        if (!c.GetRequiredService<Catalog>().TryCallable(
            receipt.Binding,
            out CallableWorkflow? target
        ))
            throw new InvalidDataException("callable_unavailable");
        return new FunctionResultContent(id, target.ModelResult(receipt.Outcome, receipt.Output!))
        {
            AdditionalProperties = new() { ["orux.invocation"] = receipt.Child },
        };
    }

    internal static JsonElement ModelOperation(OperationalValue<JsonElement> operation) =>
        operation switch
        {
            OperationalFailure failure => JsonSerializer.SerializeToElement(
                new { status = "failure", failure },
                WorkflowDesign.Json
            ),
            OperationalCancelled cancelled => JsonSerializer.SerializeToElement(
                new { status = "cancelled", evidence = cancelled.Evidence },
                WorkflowDesign.Json
            ),
            _ => throw new InvalidDataException("Invalid operational tool result.")
        };

    private static string ProviderCallId(Invocation receipt) =>
        receipt.Key[(receipt.Key.IndexOf('/') + 1)..];
}
