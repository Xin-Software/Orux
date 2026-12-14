using Orux.Core;
using System.Text.Json;
using Elsa.Extensions;
using Elsa.Workflows;
using Elsa.Workflows.Attributes;
using Elsa.Workflows.Models;

namespace Orux.Workflows;

/// <summary>Invokes a model from a workflow activity.</summary>
public interface IWorkflowModel
{
    /// <summary>Sends an activity prompt and returns the model output.</summary>
    Task<string> Invoke(WorkflowRow row, string prompt, ActivityExecutionContext context);
}

[Activity("Orux")]
public partial class WorkflowBlock : Activity
{
    /// <summary>Gets or sets the serialized workflow activity configuration.</summary>
    [Input]
    public Input<string> Settings { get; set; } = default!;

    /// <summary>Reads the configured row for the active workflow visit.</summary>
    protected WorkflowRow Row(ActivityExecutionContext c) =>
        JsonSerializer.Deserialize<WorkflowRow>(
            c.GetProperty<string>(
            "configuredRow"
        ) ?? Settings.Get(
            c
        )!,
            WorkflowDesign.Json
        )!;

    /// <summary>Executes the workflow activity and routes the result.</summary>
    protected override async ValueTask ExecuteAsync(ActivityExecutionContext c)
    {
        WorkflowRow row = Row(c);
        IBlockState db = c.GetRequiredService<IBlockState>();
        string run = c.ExecutionRunId();
        int number = db.BeginVisit(run, c.Id, row);
        db.BlockEvent(run, row.Id, c.Id, "block.started", new { row.Title, number });
        WorkflowDesign graph = c.GetRequiredService<Catalog>().DesignFor(db.BlockVersion(run))!;
        if (WorkflowCancellation.Requested(c, row))
        {
            await WorkflowCancellation.Request(c, graph, row);
            return;
        }
        OperationalLookup values = WorkflowValues.ReadOperational(c);
        try
        {
            if (graph.UsesExplicitScheduling && row.Kind is not ("Race" or "Wait for settlement"))
            {
                BoundInputs inputs = Inputs(c, graph, row, values);
                if (inputs.Contributions.Length > 0)
                    db.BlockEvent(
                        run,
                        row.Id,
                        c.Id,
                        "operation.unsuccessful_inputs",
                        new
                        {
                            inputs = inputs.Contributions.Select(
                            p => new
                            {
                                input = p.Id,
                                @case = p.Value is OperationalCancelled ? "cancelled" : "failure",
                                evidence = p.Value switch
                                {
                                    OperationalFailure f => f.Evidence,
                                    OperationalCancelled x => x.Evidence,
                                    _ => null
                                }
                            }
                        ).ToArray()
                        }
                    );
                if (inputs.Value is OperationalFailure failure)
                {
                    if (row.RecoveryInput != null && inputs.Contributions.All(
                        p => p.Id == "value" || p.Id.StartsWith(
                        "value:",
                        StringComparison.Ordinal
                    ) || p.Id.StartsWith(
                        "execution.",
                        StringComparison.Ordinal
                    )
                    ))
                        row = Recover(c, graph, row, failure);
                    else
                    {
                        await Propagate(c, row, failure);
                        return;
                    }
                }
                else if (inputs.Value is OperationalCancelled cancelled)
                {
                    await Propagate(
                    c,
                    row,
                    cancelled
                );
                    return;
                }
            }
            var typed = new TypedWorkflow(graph, c.GetRequiredService<Catalog>());
            if (c.GetProperty<string>("configuredRow") == null &&
                (row.InferenceSettings is { Count: > 0 } || row.ToolArguments is { Count: > 0 }))
            {
                row = typed.ConfigureOperational(row, values);
                c.GetRequiredService<Catalog>().Secrets.Reject(
                    JsonSerializer.Serialize(
                    row,
                    WorkflowDesign.Json
                )
                );
                c.SetProperty("configuredRow", JsonSerializer.Serialize(row, WorkflowDesign.Json));
            }
            if (graph.UsesExplicitScheduling)
                c.SetProperty(
                "configuredRow",
                JsonSerializer.Serialize(
                row,
                WorkflowDesign.Json
            )
            );
            var expanded = new Dictionary<string, string>(StringComparer.Ordinal);
            string Input(string text)
            {
                if (expanded.TryGetValue(text, out string? previous))
                    return previous;
                string value;
                string? evidence = null;
                if (row.Value == null)
                    value = WorkflowDesign.Human(row.Kind)
                    ? typed.ResolveValue(
                        new ValueBinding(
                        "template",
                        JsonSerializer.SerializeToElement(
                        text
                    )
                    ),
                        values
                    ).GetString()! : text;
                else
                {
                    JsonElement input = typed.ResolveValue(row.Value, values);
                    typed.Input(row)?.Validate(input, row.Id + ".input");
                    evidence = input.GetRawText();
                    if (row.Kind == "Call workflow" && c.GetRequiredService<Catalog>().TryCallable(
                        row.Tools![
                        0
                    ],
                        out CallableWorkflow? callable
                    ))
                        value = callable.Input.Encode(input);
                    else
                        value = WorkflowDesign.Human(row.Kind)
                            || row.Kind is "Managed Agent" or "Managed Inference"
                                or "Intelligent Dispatch"
                            ? input.GetString()!
                            : input.GetRawText();
                    if (value.Length > (typed.Input(
                        row
                    )?.ContainsContext == true ? typed.Input(
                        row
                    )!.MaximumBytes : 8192))
                        throw new InvalidDataException(
                        "Activity input exceeds size limit."
                    );
                }
                if (text == row.Text)
                    db.VisitInput(
                    c.Id,
                    "input",
                    evidence ?? JsonSerializer.Serialize(
                    value
                )
                );
                if (row.Kind == "Condition" && text == (row.Operand ?? ""))
                    db.VisitInput(
                    c.Id,
                    "operand",
                    value
                );
                expanded[text] = value;
                return value;
            }
            BlockDescriptor descriptor = c.GetRequiredService<Catalog>().Activities[row.Kind];
            if (!c.GetRequiredService<Catalog>().Grants(
                descriptor
            ))
                throw new InvalidOperationException(
                "activity_grant_denied"
            );
            if (descriptor.GrantType != null)
                c.GetRequiredService<IResourceUse>().RecordResource(
                    run,
                    c.GetRequiredService<Catalog>().Resources.Single(
                    r => r.Type == descriptor.GrantType && r.Id == descriptor.GrantId
                )
                );
            if (await Defer(c, row, Input(row.Text)))
                return;
            if (this is LoopBlock loop)
            {
                JsonElement input = typed!.ResolveValue(row.Value!, values);
                typed.Input(row)!.Validate(input, row.Id + ".input");
                await loop.Start(c, input);
                return;
            }
            if (row.Kind == "Cancel")
            {
                await WorkflowCancellation.Signal(c, graph, row);
                await Follow(c, row, "null", ["done"]);
                return;
            }
            if (row.Kind == "Race")
            {
                if (c.WorkflowExecutionContext.GetProperty<string>("Orux:Race:" + row.Id) != null)
                {
                    await c.CompleteActivityWithOutcomesAsync("ignored");
                    return;
                }
                // Native Cascade coalesces arrivals in one scheduling wave. Its
                // scheduling producer is the first completion, including an
                // operational case. Race never implicitly recovers a failure.
                (WorkflowRow Row, WorkflowRoute Route) contribution = typed!.RaceInputs(
                    row
                ).Single(
                    p => p.Row.Id == c.SchedulingActivityId
                );
                OperationalValue<JsonElement> operation = WorkflowValues.ReadOperational(
                    c
                )(
                    TypedWorkflow.PortKey(
                    contribution.Row,
                    contribution.Route.Id
                )
                ) ?? throw new InvalidDataException(
                    "Missing race contribution."
                );
                string port = operation is Successful<JsonElement> ? WorkflowOutcome.PortId(
                    row.Id,
                    contribution.Row.Id
                ) : "operational";
                c.WorkflowExecutionContext.SetProperty(
                    "Orux:Race:" + row.Id,
                    JsonSerializer.Serialize(
                        new { visit = c.Id, source = contribution.Row.Id, port }
                    )
                );
                await WorkflowCancellation.Signal(c, graph, row);
                if (operation is Successful<JsonElement> value)
                    await Follow(
                    c,
                    row,
                    value.Value.GetRawText(),
                    [port]
                );
                else await Propagate(c, row, operation);
                return;
            }
            if (row.Kind == "Wait for settlement")
            {
                string key = "Orux:Settlement:" + row.Id;
                string? leader = c.WorkflowExecutionContext.GetProperty<string>(key);
                if (leader != null && leader != c.Id)
                {
                    await c.CompleteActivityWithOutcomesAsync("ignored");
                    return;
                }
                c.WorkflowExecutionContext.SetProperty(key, c.Id);
                if (WorkflowCancellation.Settled(c))
                    await CompleteSettlement(c, graph, row);
                else c.CreateBookmark(
                    new CreateBookmarkArgs
                    {
                        BookmarkName = WorkflowCancellation.SettlementBookmark,
                        Callback = ResumeSettlement
                    }
                );
                return;
            }
            if (row.Kind == "Workflow Input")
            {
                JsonElement admitted = typed.ResolveValue(
                    new ValueBinding(
                    "reference",
                    Source: "input"
                ),
                    values
                );
                await Follow(c, row, admitted.GetRawText(), ["done"]);
                return;
            }
            if (row.Kind == "Return")
            {
                JsonElement returned = typed.ResolveValue(row.Value!, values);
                typed.Input(row)!.Validate(returned, row.Id + ".input");
                EnsureReturnSettled(c);
                db.VisitInput(c.Id, "input", returned.GetRawText());
                await Follow(c, row, returned.GetRawText(), ["done"]);
                return;
            }
            if (row.Kind == "Set variable")
            {
                JsonElement operand = typed.ResolveValue(row.Value!, values);
                db.VisitInput(c.Id, "input", operand.GetRawText());
                WorkflowVariable variable = typed.Variable(row);
                string assigned = graph.UsesExplicitScheduling && variable.Scope == "run"
                    ? WorkflowValues.Assign(c, graph, variable, operand, row.Op == "add")
                    : db.AssignTypedVariable(run, c.Id, variable, operand, row.Op == "add");
                await Follow(c, row, assigned, ["done"]);
                return;
            }
            if (row.Kind == "Condition")
            {
                JsonElement left = typed.ResolveValue(row.Value!, values);
                JsonElement right = row.Right == null ? default : typed.ResolveValue(
                    row.Right,
                    values
                );
                if (row.Right != null)
                    TypedWorkflow.Comparison(
                    typed.SourceSchema(
                    row.Value!.Source!
                )
                ).Validate(
                    right,
                    row.Id + ".right"
                );
                db.VisitInput(c.Id, "input", left.GetRawText());
                if (row.Right != null)
                    db.VisitInput(c.Id, "operand", right.GetRawText());
                bool matches = row.Op switch
                {
                    "isNull" => left.ValueKind == JsonValueKind.Null,
                    "isNotNull" => left.ValueKind != JsonValueKind.Null,
                    "greater" => left.GetDecimal() > right.GetDecimal(),
                    "atLeast" => left.GetDecimal() >= right.GetDecimal(),
                    "equals" => JsonElement.DeepEquals(left, right),
                    _ => throw new InvalidDataException("Unsupported comparison.")
                };
                string outcome = matches ? "true" : "false";
                await Follow(c, row, outcome, [outcome]);
                return;
            }
            if (row.Kind is "Construct Object" or "Construct Array" or "Convert"
                or "Fallback" or "Format text")
            {
                JsonElement result = typed.ResolveValue(row.Value!, values);
                typed.Output(row).Validate(result, row.Id + ".result");
                await Follow(c, row, result.GetRawText(), ["done"]);
                return;
            }
            if (graph.UsesExplicitScheduling && Operation != null && this is ModuleActivity)
            {
                await StartOperation(c, row, Input(row.Text));
                return;
            }
            if (this is ITypedModuleActivity native)
            {
                JsonElement input = typed.ResolveValue(row.Value!, values);
                typed.Input(row)!.Validate(input, row.Id + ".input");
                db.VisitInput(c.Id, "input", input.GetRawText());
                (JsonElement value, string? outcome) = await native.InvokeValue(c, input);
                if (!descriptor.Exits.Contains(
                    outcome
                ))
                    throw new InvalidDataException(
                    "Invalid activity outcome."
                );
                await Follow(c, row, value.GetRawText(), [outcome]);
                return;
            }
            if (this is DynamicModuleActivity module)
            {
                (string Output, string Outcome) result = await module.InvokeAsync(
                    c,
                    Input(
                    row.Text
                )
                );
                if (!(typed.ProjectsCallableOutcomes(
                    row
                ) ? typed.DeclaredOutcomes(
                    row
                ).Any(
                    o => o.Id == result.Outcome
                ) : descriptor.Exits.Contains(
                    result.Outcome
                )) || result.Output.Length > (typed.Output(
                    row,
                    result.Outcome
                ).ContainsContext ? typed.Output(
                    row,
                    result.Outcome
                ).MaximumBytes : 8192))
                    throw new InvalidDataException("invalid_activity_result");
                await Follow(c, row, result.Output, [result.Outcome]);
                return;
            }
            if (WorkflowDesign.Human(row.Kind))
            {
                bool initial = graph.Start == row.Id && values(row.Id) == null;
                if (initial && !(row.Kind == "Confirmation"
                    && c.GetRequiredService<IWorkflowInvocations>().IsChild(run)))
                {
                    await HumanAnswer(c, row, c.GetWorkflowInput<string>("prompt") ?? "");
                    return;
                }
                string[] options =
                    row.Kind == "Text input"
                        ? []
                        : row.Routes.Where(
                            r => r.Id is not ("failed" or "operational")
                        ).Select(
                            r => r.Id
                        ).ToArray();
                db.StageQuestion(run, c.Id, row.Id, row.Kind, row.Title, Input(row.Text), options);
                c.CreateBookmark(Resume);
                return;
            }
            if (row.Kind is "Parallel" or "Join" or "Merge")
            {
                await Follow(
                    c,
                    row,
                    "null",
                    row.Kind == "Parallel" ? WorkflowDesign.Ports(
                    row
                ) : ["done"]
                );
                return;
            }
            throw new InvalidOperationException("Unsupported typed workflow activity.");
        }
        catch (Exception e)
            when (e is not OperationCanceledException
                && !c.CancellationToken.IsCancellationRequested
                && KnownOperational(e)
            )
        {
            await Fail(
                c,
                row,
                graph.Data != null && e.Data.Contains(
                "orux.value"
            ) ? e.Message : e.GetType().Name,
                e.Data.Contains(
                    "orux.value"
                ) ? "contract_invalid" : "activity_failed",
                e.Data[
                    "orux.diagnostic"
                ] as string
            );
        }
    }

    internal async ValueTask ResumeOperationCancellation(ActivityExecutionContext context)
    {
        WorkflowRow row = Row(context);
        WorkflowDesign graph = context.GetRequiredService<Catalog>().DesignFor(
            context.GetRequiredService<IBlockState>().BlockVersion(
            context.ExecutionRunId()
        )
        )!;
        await WorkflowCancellation.Complete(context, graph, row);
    }

    private async ValueTask ResumeSettlement(ActivityExecutionContext context)
    {
        if (!WorkflowCancellation.Settled(
            context
        ))
            throw new InvalidOperationException(
            "operations_not_settled"
        );
        WorkflowDesign graph = context.GetRequiredService<Catalog>().DesignFor(
            context.GetRequiredService<IBlockState>().BlockVersion(
            context.ExecutionRunId()
        )
        )!;
        await CompleteSettlement(context, graph, Row(context));
    }

    private static async ValueTask CompleteSettlement(
        ActivityExecutionContext context,
        WorkflowDesign graph,
        WorkflowRow row
    )
    {
        BoundInputs inputs = Inputs(context, graph, row);
        if (inputs.Value is OperationalFailure failure)
            await Propagate(context, row, failure);
        else if (inputs.Value is OperationalCancelled cancelled)
            await Propagate(
            context,
            row,
            cancelled
        );
        else await Follow(context, row, "null", ["done"]);
    }

    private static void EnsureReturnSettled(ActivityExecutionContext context)
    {
        WorkflowExecutionContext execution = context.WorkflowExecutionContext;
        var ancestors = new HashSet<string>();
        for (ActivityExecutionContext? current = context;
            current != null;
            current = current.ParentActivityExecutionContext)
            ancestors.Add(current.Id);
        if (execution.Scheduler.HasAny || execution.Bookmarks.Count != 0 ||
            execution.ActivityExecutionContexts.Any(
                c => !ancestors.Contains(c.Id)
                    && c.Status is ActivityStatus.Pending or ActivityStatus.Running
                        or ActivityStatus.Faulted
            ))
            throw new InvalidOperationException("return_has_outstanding_execution");
        string run = context.ExecutionRunId();
        IRunDispatch dispatch = context.GetRequiredService<IRunDispatch>();
        if (dispatch.IsCancelling(
            run
        ) || dispatch.Ambiguous(
            run
        ) || context.GetRequiredService<IWorkflowInvocations>().HasUnsettledChildren(
            run
        ))
            throw new InvalidOperationException("return_has_unsettled_operations");
    }

    /// <summary>Allows a derived activity to defer completion while it waits for work.</summary>
    protected virtual ValueTask<bool> Defer(
        ActivityExecutionContext context,
        WorkflowRow row,
        string input
    ) =>
        ValueTask.FromResult(false);

    /// <summary>Records and propagates a workflow activity failure.</summary>
    protected static async ValueTask Fail(
        ActivityExecutionContext c,
        WorkflowRow row,
        string reason,
        string code = "activity_failed",
        string? diagnostic = null
    )
    {
        string run = c.ExecutionRunId();
        IBlockState db = c.GetRequiredService<IBlockState>();
        WorkflowDesign graph = c.GetRequiredService<Catalog>().DesignFor(db.BlockVersion(run))!;
        db.BlockEvent(
            run,
            row.Id,
            c.Id,
            "block.failed",
            new { row.Title, reason }
        );
        if (reason is "child_uncertain" or "child_interrupted"
            || c.GetRequiredService<IRunDispatch>().IsCancelling(run))
            throw new InvalidOperationException("Child execution has not safely settled.");
        await Propagate(c, row, Failure(c, code, diagnostic), true);
    }

    /// <summary>Resumes the activity and reports known failures as operational results.</summary>
    protected static async ValueTask ResumeChecked(
        ActivityExecutionContext c,
        WorkflowRow row,
        Func<ValueTask> resume
    )
    {
        try { await resume(); }
        catch (Exception error) when (KnownOperational(
            error
        ) && !c.CancellationToken.IsCancellationRequested)
        {
            await Fail(
                c,
                row,
                error.GetType().Name,
                error.Data.Contains(
                "orux.value"
            ) ? "contract_invalid" : "activity_failed",
                error.Data[
                "orux.diagnostic"
            ] as string
            );
        }
    }

    private async ValueTask Resume(ActivityExecutionContext c)
    {
        WorkflowRow row = Row(c);
        await ResumeChecked(
            c,
            row,
            () => HumanAnswer(
            c,
            row,
            c.GetRequiredService<IBlockState>().QuestionAnswer(
            c.Id
        )
        )
        );
    }

    private static async ValueTask HumanAnswer(
        ActivityExecutionContext c,
        WorkflowRow row,
        string answer
    )
    {
        string exit =
            row.Kind == "Text input"
                ? "done"
                : row.Routes.FirstOrDefault(
                    r => r.Id == answer && r.Id is not ("failed" or "operational")
                )?.Id
                    ?? throw new InvalidDataException("invalid_choice");
        await Follow(c, row, answer, [exit]);
    }

    /// <summary>Persists the activity output and follows the selected outcomes.</summary>
    protected static async ValueTask Follow(
        ActivityExecutionContext c,
        WorkflowRow row,
        string output,
        string[] exits
    )
    {
        IBlockState db = c.GetRequiredService<IBlockState>();
        string run = c.ExecutionRunId();
        Catalog catalog = c.GetRequiredService<Catalog>();
        WorkflowDesign graph = catalog.DesignFor(db.BlockVersion(run))!;
        var typed = new TypedWorkflow(graph, catalog);
        if (graph.UsesExplicitScheduling && exits.Any(
            exit => exit is "operational" or "failed" || !row.Routes.Any(
            r => r.Id == exit
        )
        ))
            throw new InvalidOperationException(
                "An activity cannot publish success on an operational or undeclared outcome."
            );
        if (graph.UsesExplicitScheduling && (exits.Distinct().Count() != exits.Length ||
            (row.Kind == "Parallel"
                ? !exits.ToHashSet().SetEquals(
                    row.Routes.Where(
                    r => r.Id is not ("failed" or "operational")
                ).Select(
                    r => r.Id
                )
                )
                : exits.Length != 1)))
            throw new InvalidDataException(
                "Only Parallel may activate multiple execution outcomes."
            );
        JsonElement element;
        {
            output = row.Kind switch
            {
                "Parallel" => "null",
                "Confirmation" => exits.Single() == "approve" ? "true" : "false",
                "Choice" => row.Routes.Single(r => r.Id == exits.Single())
                    .Output?.Value.GetRawText()
                    ?? throw new InvalidDataException("Missing Choice output value."),
                "Text input" or "Managed Agent" or "Managed Inference"
                    when row.ResponseSchema == null => JsonSerializer.Serialize(output),
                _ => output
            };
            element = JsonSerializer.Deserialize<JsonElement>(output);
            foreach (string exit in exits) typed.Output(
                row,
                exit
            ).Validate(
                element,
                row.Id + "." + exit
            );
            catalog.Secrets.Reject(output);
        }
        foreach (string exit in exits) db.VisitOutput(c.Id, output, exit);
        WorkflowValues.Output(c, graph, row, exits, new Successful<JsonElement>(element));

        foreach (
            WorkflowRoute? route in graph
                .Rows.Single(r => r.Id == row.Id)
                .Routes.Where(r => exits.Contains(r.Id))
        )
        {
            if (route.To == "$finish")
            {
                if (row.Kind != "Return")
                    throw new InvalidOperationException(
                    "Only Return completes a workflow."
                );
                JsonElement returned = JsonSerializer.Deserialize<JsonElement>(output);
                typed.ReturnContract(row).Validate(returned, row.Id + ".return");
                catalog.Secrets.Reject(output);
                if (output.Length > (typed.ReturnContract(
                    row
                ).ContainsContext ? typed.ReturnContract(
                    row
                ).MaximumBytes : 8192))
                    throw new InvalidDataException(
                    "Workflow result exceeds size limit."
                );
                db.SetReply(run, c.Id, row.Outcome);
                c.WorkflowExecutionContext.Output["result"] = returned;
            }
            else db.RouteInput(run, row.Id, route.To!, "", route.Grants, false);
            db.BlockEvent(
                run,
                row.Id,
                c.Id,
                "block.routed",
                new
                {
                    row.Title,
                    exit = route.Id,
                    route.Label,
                    destination = route.To,
                }
            );
        }
        await c.CompleteActivityWithOutcomesAsync(exits);
    }

}
