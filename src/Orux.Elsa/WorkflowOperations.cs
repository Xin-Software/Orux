using System.Text.Json;
using Elsa.Extensions;
using Elsa.Workflows;
using Elsa.Workflows.Models;
using Orux.Core;

namespace Orux.Workflows;

public partial class WorkflowBlock
{
    private static BoundInputs Inputs(
        ActivityExecutionContext c,
        WorkflowDesign graph,
        WorkflowRow row,
        OperationalLookup? values = null
    )
    {
        var typed = new TypedWorkflow(graph, c.GetRequiredService<Catalog>());
        return OperationBindings.Resolve(
            typed,
            row,
            values ?? WorkflowValues.ReadOperational(
            c
        ),
            WorkflowValues.Continuations(
            c,
            graph,
            row
        )
        );
    }

    internal static BoundInputs Inputs(
        TypedWorkflow typed,
        WorkflowRow row,
        IReadOnlyDictionary<string, OperationalValue<JsonElement>> values,
        UnsuccessfulInput[] continuations
    ) =>
        OperationBindings.Resolve(
            typed,
            row,
            key => values.TryGetValue(
            key,
            out OperationalValue<JsonElement> value
        ) ? value : (OperationalValue<JsonElement>?)null,
            continuations
        );

    private static WorkflowRow Recover(
        ActivityExecutionContext c,
        WorkflowDesign graph,
        WorkflowRow row,
        OperationalFailure failure
    )
    {
        OperationalLookup values = WorkflowValues.ReadOperational(c, failure);
        OperationalValue<JsonElement> replacement = new TypedWorkflow(
            graph,
            c.GetRequiredService<Catalog>()
        ).ResolveOperational(
            row.RecoveryInput!,
            values
        );
        if (replacement is not Successful<JsonElement> success)
            throw new InvalidOperationException(
            "Recovery configuration did not produce an input."
        );
        WorkflowRow recovered = row with
        {
            Value = new(
            "literal",
            success.Value
        ),
            RecoveryInput = null,
            Text = ""
        };
        new TypedWorkflow(
            graph,
            c.GetRequiredService<Catalog>()
        ).Input(
            recovered
        )?.Validate(
            success.Value,
            row.Id + ".recoveryInput"
        );
        c.GetRequiredService<IBlockState>().BlockEvent(
            c.ExecutionRunId(),
            row.Id,
            c.Id,
            "operation.recovering",
            new { failure.Evidence }
        );
        return recovered;
    }

    internal static async ValueTask Propagate(
        ActivityExecutionContext c,
        WorkflowRow row,
        OperationalValue<JsonElement> value,
        bool produced = false
    )
    {
        if (value is Successful<JsonElement>)
            throw new InvalidOperationException(
            "Expected an unsuccessful operational case."
        );
        IBlockState db = c.GetRequiredService<IBlockState>();
        string run = c.ExecutionRunId();
        WorkflowDesign graph = c.GetRequiredService<Catalog>().DesignFor(db.BlockVersion(run))!;
        if (c.GetRequiredService<IRunDispatch>().OperationUncertain(
            run,
            c.Id
        ))
            throw new InvalidOperationException(
            "Uncertain operations cannot propagate normally."
        );
        string kind = value is OperationalFailure ? "failure" : "cancelled";
        string envelope = JsonSerializer.Serialize(value, WorkflowDesign.Json);
        OperationalOrigin origin = OperationEvidence.Origin(value);
        db.RecordOperationalResult(
            run,
            c.Id,
            value is OperationalFailure ? UnsuccessfulCase.Failure : UnsuccessfulCase.Cancelled,
            produced,
            origin
        );
        c.SetProperty("operationalCase", kind);
        db.VisitOutput(
            c.Id,
            JsonSerializer.Deserialize<JsonElement>(
            envelope
        ).GetProperty(
            "payload"
        ).GetRawText(),
            "operational",
            kind
        );
        ControlFlow flow = ControlFlow.For(graph);
        WorkflowRoute? derived = flow.Derived.GetValueOrDefault(row.Id);
        if (derived != null && flow.RequiresSettlement.Contains(
            row.Id
        ) && !WorkflowCancellation.Settled(
            c
        ))
        {
            WorkflowValues.PendingSettlement(c, row, value);
            c.CreateBookmark(
                new CreateBookmarkArgs
                {
                    BookmarkName = WorkflowCancellation.SettlementBookmark,
                    Callback = ResumePropagation
                }
            );
            return;
        }
        await Deliver(c, graph, row, value, derived, envelope);
    }

    private static async ValueTask ResumePropagation(ActivityExecutionContext c)
    {
        WorkflowDesign graph = c.GetRequiredService<Catalog>().DesignFor(
            c.GetRequiredService<IBlockState>().BlockVersion(
            c.ExecutionRunId()
        )
        )!;
        WorkflowRow row = graph.Rows.Single(r => r.Id == c.Activity.Id);
        ControlFlow flow = ControlFlow.For(graph);
        if (!flow.RequiresSettlement.Contains(row.Id) || !WorkflowCancellation.Settled(c))
            throw new InvalidOperationException("operations_not_settled");
        WorkflowRoute route = flow.Derived[row.Id];
        OperationalValue<JsonElement> value = WorkflowValues.ReadOperational(
            c
        )(
            TypedWorkflow.PortKey(
            row,
            route.Id
        )
        )
            ?? throw new InvalidDataException("Missing unsettled operational value.");
        if (value is Successful<JsonElement>)
            throw new InvalidDataException(
            "Invalid settlement result."
        );
        await Deliver(
            c,
            graph,
            row,
            value,
            route,
            JsonSerializer.Serialize(
            value,
            WorkflowDesign.Json
        )
        );
    }

    private static async ValueTask Deliver(
        ActivityExecutionContext c,
        WorkflowDesign graph,
        WorkflowRow row,
        OperationalValue<JsonElement> value,
        WorkflowRoute? derived,
        string envelope
    )
    {
        IBlockState db = c.GetRequiredService<IBlockState>();
        string run = c.ExecutionRunId();
        if (row.Kind == "Return" || derived?.To == ControlFlow.Exit)
        {
            // Elsa normally burns the resumed bookmark after the callback returns.
            // Intrinsic completion can occur inside that callback, after consumption.
            if (derived != null)
                ClearResumedBookmark(c);
            EnsureReturnSettled(c);
            if (derived != null)
                db.BlockEvent(
                    run,
                    row.Id,
                    c.Id,
                    "operation.continuation",
                    new { inferred = true, destination = ControlFlow.Exit }
                );
            db.SetReply(run, c.Id);
            db.PutBlockValue(run, "reply.operation", envelope);
            c.WorkflowExecutionContext.Output["operation"] = envelope;
            await c.CompleteActivityWithOutcomesAsync(derived?.Id ?? "done");
            return;
        }
        WorkflowRoute[] routes = graph.Rows.Single(r => r.Id == row.Id).Routes;
        WorkflowRoute[] application = ApplicationRoutes(routes);
        if (row.Kind == "Parallel" && routes.All(r => r.Id != "operational"))
        {
            // A Parallel activates every declared branch; these outcomes are not alternatives.
            WorkflowValues.Output(c, graph, row, application.Select(r => r.Id).ToArray(), value);
            foreach (WorkflowRoute? branch in application)
                db.RouteInput(run, row.Id, branch.To!, "", branch.Grants, false);
            await c.CompleteActivityWithOutcomesAsync(application.Select(r => r.Id).ToArray());
            return;
        }
        WorkflowRoute route = routes.SingleOrDefault(
            r => r.Id == "operational"
        ) ?? derived ?? application.Single();
        WorkflowValues.Output(c, graph, row, [route.Id], value);
        if (route.To == "$finish")
            throw new InvalidOperationException(
            "Operational completion requires Return."
        );
        db.RouteInput(run, row.Id, route.To!, "", route.Grants, false);
        db.BlockEvent(
            run,
            row.Id,
            c.Id,
            "operation.continuation",
            new { inferred = derived != null || route.Id != "operational", destination = route.To }
        );
        await c.CompleteActivityWithOutcomesAsync(route.Id);
    }

    private static WorkflowRoute[] ApplicationRoutes(WorkflowRoute[] routes) =>
        routes.Where(r => r.Id is not ("failed" or "operational")).ToArray();

    private static void ClearResumedBookmark(ActivityExecutionContext c)
    {
        WorkflowExecutionContext execution = c.WorkflowExecutionContext;
        if (execution.ResumedBookmarkContext?.Bookmark is { AutoBurn: true } current &&
            current.ActivityInstanceId == c.Id && execution.Bookmarks.Count == 1 &&
            execution.Bookmarks.Single().Id == current.Id)
            c.ClearBookmarks();
    }
    internal static OperationalFailure Failure(
        ActivityExecutionContext context,
        string code,
        string? diagnostic
    ) => new(
        diagnostic switch
        {
            string s when s.StartsWith("capacity:", StringComparison.Ordinal) =>
                "capacity_exceeded",
            "conversion" => "conversion_invalid",
            "tool_output" => "tool_output_invalid",
            "permission" => "permission_denied",
            "call_count" => "call_count_invalid",
            _ => code,
        },
        diagnostic switch
        {
            string s when s.StartsWith("capacity:", StringComparison.Ordinal) => s[
                "capacity:".Length..
            ],
            "conversion" => "The value could not be converted to the requested type.",
            "tool_output" => "The tool returned a value incompatible with its output contract.",
            "permission" => "The required resource grant was denied.",
            "context_limit" => "The explicit Context exceeds the configured "
                + "provider request limit. No model request was dispatched.",
            "call_count" => "Intelligent Dispatch requires exactly one callable selection. "
                + "No children were admitted.",
            _ => "The operation could not satisfy its declared contract.",
        },
        new(context.ExecutionRunId(), context.Id)
    );

    internal static bool KnownOperational(Exception error) =>
        error.Data.Contains("orux.value") || error.Data["orux.diagnostic"] switch
        {
            "permission" or "tool_output" or "conversion" => true,
            "call_count" or "context_limit" => true,
            _ => false
        };
}

file static class OperationEvidence
{
    internal static OperationalOrigin Origin(OperationalValue<JsonElement> value)
    {
        EvidenceReference? Reference(
            FailureEvidence? evidence
        ) => evidence == null ? null : new(
            evidence.RunId,
            evidence.VisitId
        );
        OperationalOrigin origin = value switch
        {
            OperationalFailure failure => new OperationalOrigin(
                failure.Code,
                failure.Message,
                null,
                Reference(
                failure.Evidence
            )
            ),
            OperationalCancelled cancelled => new OperationalOrigin(
                null,
                null,
                cancelled.SourceId,
                Reference(
                cancelled.Evidence
            )
            ),
            _ => throw new InvalidOperationException("Expected an unsuccessful operational case.")
        };
        return origin;
    }
}

file static class OperationBindings
{
    internal static BoundInputs Resolve(
        TypedWorkflow typed,
        WorkflowRow row,
        OperationalLookup values,
        UnsuccessfulInput[] continuations
    )
    {
        var bindings = new List<KeyValuePair<string, ValueBinding>>();
        void Add(string id, ValueBinding? binding)
        {
            if (binding != null)
                bindings.Add(new(id, binding));
        }
        Add("value", row.Value);
        Add("right", row.Right);
        if (WorkflowDesign.Human(
            row.Kind
        ) && row.Value == null)
            Add(
            "value",
            new(
            "template",
            JsonSerializer.SerializeToElement(
            row.Text
        )
        )
        );
        foreach ((string? id, ValueBinding? binding) in row.InferenceSettings ?? []) Add(
            "setting." + id,
            binding
        );
        IEnumerable<UnsuccessfulInput> Contributions() => continuations
            .Concat(
                bindings.SelectMany(
                p => typed.OperationalSources(p.Value, values)
                .Select(
                    source => source with { Id = p.Key + ":" + source.Id }
                )
            )
            ).DistinctBy(
                    p => p.Id
                );
        bool bypass = Contributions().Any();
        string[] selected = SelectedTools(row, typed, values, bypass);
        foreach (string tool in selected)
            foreach ((string? id, ValueBinding? binding) in row.ArgumentsFor(
                tool
            ) ?? []) Add(
                "tool." + tool + "." + id,
                binding
            );
        UnsuccessfulInput[] unsuccessful = Contributions().ToArray();
        if (unsuccessful.Length > 0)
            return FunctionalInputs.Resolve(
                unsuccessful.Select(
                p => new OperationalInput(
                p.Id,
                true,
                p.Value
            )
            )
            );
        return FunctionalInputs.Resolve(
            bindings.Select(
            p => new OperationalInput(
            p.Key,
            true,
            typed.ResolveOperational(
            p.Value,
            values
        )
        )
        )
        );
    }

    private static string[] SelectedTools(
        WorkflowRow row,
        TypedWorkflow typed,
        OperationalLookup values,
        bool bypass
    )
    {
        string[] selected = row.Tools ?? [];
        if (row.InferenceSettings?.TryGetValue("tools", out ValueBinding? selection) == true)
        {
            // An unavailable/unsuccessful selector cannot make any configured tool applicable.
            selected = [];
            if (!typed.OperationalSources(selection, values).Any())
            {
                try
                {
                    if (typed.ResolveOperational(
                        selection,
                        values
                    ) is Successful<JsonElement> selectedValue)
                    {
                        TypedWorkflow.Settings["tools"].Validate(selectedValue.Value, "tools");
                        selected = selectedValue.Value.Deserialize<string[]>()!;
                    }
                }
                catch (InvalidDataException) when (bypass) { }
                catch (KeyNotFoundException) when (bypass) { }
            }
        }
        return selected;
    }
}
