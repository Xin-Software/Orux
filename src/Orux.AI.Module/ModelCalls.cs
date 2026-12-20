using System.Text.Json;
using Elsa.Extensions;
using Elsa.Workflows;
using Elsa.Workflows.Models;
using Microsoft.Extensions.AI;
using Orux.Core;
using Orux.Workflows;

namespace Orux.AI;

public abstract partial class CallableModelActivity
{
    private async ValueTask CompleteTurn(
        ActivityExecutionContext c,
        WorkflowRow row,
        ModelTurn turn,
        int round
    )
    {
        string run = c.ExecutionRunId();
        Catalog catalog = c.GetRequiredService<Catalog>();
        WorkflowModel model = c.GetRequiredService<WorkflowModel>();
        var calls = new ModelCalls(c, row, run, catalog);
        ChatMessage[] response = turn.Messages;
        string? checkpoint = turn.Checkpoint;
        FunctionCallContent[] pending =
            (
                row.Kind == "Intelligent Dispatch"
                    ? response.SelectMany(m => m.Contents)
                    : response.LastOrDefault()?.Contents ?? []
            ).OfType<FunctionCallContent>().ToArray();
        if (pending.Length == 0)
        {
            if (row.Kind == "Intelligent Dispatch")
                throw ValueSchema.Error(
                    "dispatch",
                    "Select exactly one assigned callable workflow."
                );
            string text = response.LastOrDefault()?.Text ?? "";
            model.ValidateResult(row, text);
            if (checkpoint != null)
                model.SaveAgentSession(row, c, checkpoint);
            await Follow(c, row, text, ["done"]);
            return;
        }
        if (row.Kind == "Intelligent Dispatch"
            && pending.Length > 1
            && catalog.UsesTypedData(c.GetRequiredService<IBlockState>().BlockVersion(run)))
        {
            throw new InvalidDataException("dispatch_requires_single_call")
            {
                Data = { ["orux.diagnostic"] = "call_count" },
            };
        }
        if (checkpoint != null)
        {
            catalog.Secrets.Reject(checkpoint);
            Capacity.Check(
                "checkpoint",
                System.Text.Encoding.UTF8.GetByteCount(checkpoint),
                Capacity.Current.ContextBytes
            );
        }
        if (c.GetRequiredService<IResourceUse>() is IBrainGuidance access
            && access.RestrictedIntegration(run))
            throw new InvalidDataException("integration_tool_forbidden");
        WorkflowCall[] batch = pending.Select(call => calls.Bind(call, round)).ToArray();
        string bookmark = WorkflowCall.WaitId(run, c.Id, round);
        c.GetRequiredService<IWorkflowInvocations>().BeginCalls(run, c.Id, bookmark, batch, true);
        c.SetProperty("agentSession", checkpoint);
        c.SetProperty("callRound", round);
        c.CreateBookmark(new CreateBookmarkArgs { BookmarkId = bookmark, Callback = ResumeTools });
    }
}

file sealed class ModelCalls(
    ActivityExecutionContext c,
    WorkflowRow row,
    string run,
    Catalog catalog
)
{
    private readonly Dictionary<string, CallableWorkflow> targets = (row.Tools ?? [])
        .Where(t => catalog.TryCallable(t, out _))
        .Select(
            t =>
            {
                catalog.TryCallable(t, out CallableWorkflow? target);
                return target!;
            }
        )
        .ToDictionary(t => t.Name);
    internal WorkflowCall Bind(FunctionCallContent call, int round)
    {
        if (
            string.IsNullOrEmpty(call.CallId)
            || !targets.TryGetValue(call.Name, out CallableWorkflow? target)
        )
            throw ValueSchema.Error("dispatch", "The response selected an unknown callable.");
        JsonElement args = JsonSerializer.SerializeToElement(call.Arguments);
        JsonElement? delegation = row.SeparateDelegation(target.Binding, ref args);
        if (row.ArgumentsFor(target.Binding) is { } bound)
        {
            IBlockState db = c.GetRequiredService<IBlockState>();
            var typed = new TypedWorkflow(catalog.DesignFor(db.BlockVersion(run))!, catalog);
            OperationalLookup values = WorkflowValues.ReadOperational(c);
            Dictionary<string, JsonElement> fields =
                args.Deserialize<Dictionary<string, JsonElement>>()
                ?? throw new InvalidDataException("invalid_tool_arguments");
            if (bound.Keys.Any(fields.ContainsKey))
                throw ValueSchema.Error(
                    "arguments",
                    "A model cannot supply workflow-owned arguments."
                );
            foreach ((string key, ValueBinding binding) in bound)
                fields.Add(key, typed.ResolveValue(binding, values));
            args = JsonSerializer.SerializeToElement(fields);
        }
        return new WorkflowCall(
            round + "/" + call.CallId,
            target.Binding,
            target.Input.ToolInput(args),
            delegation
        );
    }
}
