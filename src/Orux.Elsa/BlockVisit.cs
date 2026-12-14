using Orux.Core;
using System.Text.Json;
using Elsa.Extensions;
using Elsa.Workflows;
using Elsa.Workflows.Models;

namespace Orux.Workflows;

public partial class WorkflowBlock
{
    private sealed class BlockVisit(
        WorkflowBlock block,
        ActivityExecutionContext c,
        IBlockState db,
        WorkflowDesign graph,
        string run,
        OperationalLookup values
    )
    {
        internal async ValueTask Execute(
            WorkflowRow row,
            TypedWorkflow typed,
            BlockDescriptor descriptor
        )
        {
            var input = new VisitInput(c, db, row, typed, values);
            string text = input.Read();
            if (await block.Defer(c, row, text))
                return;
            if (block is LoopBlock loop)
            {
                JsonElement value = typed.ResolveValue(row.Value!, values);
                typed.Input(row)!.Validate(value, row.Id + ".input");
                await loop.Start(c, value);
                return;
            }
            switch (row.Kind)
            {
                case "Cancel":
                    await WorkflowCancellation.Signal(c, graph, row);
                    await Follow(c, row, "null", ["done"]);
                    break;
                case "Race":
                    await Race(row, typed);
                    break;
                case "Wait for settlement":
                    await WaitForSettlement(row);
                    break;
                default:
                    await ExecuteValue(row, typed, text, descriptor);
                    break;
            }
        }

        private async ValueTask Race(WorkflowRow row, TypedWorkflow typed)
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
            ).Single(p => p.Row.Id == c.SchedulingActivityId);
            OperationalValue<JsonElement> operation = WorkflowValues.ReadOperational(
                c
            )(
                TypedWorkflow.PortKey(contribution.Row, contribution.Route.Id)
            ) ?? throw new InvalidDataException("Missing race contribution.");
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
                await Follow(c, row, value.Value.GetRawText(), [port]);
            else
                await Propagate(c, row, operation);
        }

        private async ValueTask WaitForSettlement(WorkflowRow row)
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
            else
                c.CreateBookmark(
                    new CreateBookmarkArgs
                    {
                        BookmarkName = WorkflowCancellation.SettlementBookmark,
                        Callback = block.ResumeSettlement
                    }
                );
        }

        private async ValueTask ExecuteValue(
            WorkflowRow row,
            TypedWorkflow typed,
            string text,
            BlockDescriptor descriptor
        )
        {
            switch (row.Kind)
            {
                case "Workflow Input":
                    JsonElement admitted = typed.ResolveValue(
                        new ValueBinding("reference", Source: "input"),
                        values
                    );
                    await Follow(c, row, admitted.GetRawText(), ["done"]);
                    return;
                case "Return":
                    JsonElement returned = typed.ResolveValue(row.Value!, values);
                    typed.Input(row)!.Validate(returned, row.Id + ".input");
                    EnsureReturnSettled(c);
                    db.VisitInput(c.Id, "input", returned.GetRawText());
                    await Follow(c, row, returned.GetRawText(), ["done"]);
                    return;
                case "Set variable":
                    JsonElement operand = typed.ResolveValue(row.Value!, values);
                    db.VisitInput(c.Id, "input", operand.GetRawText());
                    WorkflowVariable variable = typed.Variable(row);
                    string assigned = graph.UsesExplicitScheduling && variable.Scope == "run"
                        ? WorkflowValues.Assign(c, graph, variable, operand, row.Op == "add")
                        : db.AssignTypedVariable(run, c.Id, variable, operand, row.Op == "add");
                    await Follow(c, row, assigned, ["done"]);
                    return;
                case "Condition":
                    await Compare(row, typed);
                    return;
                case "Construct Object":
                case "Construct Array":
                case "Convert":
                case "Fallback":
                case "Format text":
                    JsonElement result = typed.ResolveValue(row.Value!, values);
                    typed.Output(row).Validate(result, row.Id + ".result");
                    await Follow(c, row, result.GetRawText(), ["done"]);
                    return;
                default:
                    await ExecuteModule(row, typed, text, descriptor);
                    return;
            }
        }

        private async ValueTask Compare(WorkflowRow row, TypedWorkflow typed)
        {
            JsonElement left = typed.ResolveValue(row.Value!, values);
            JsonElement right = row.Right == null ? default : typed.ResolveValue(row.Right, values);
            if (row.Right != null)
                TypedWorkflow.Comparison(
                typed.SourceSchema(row.Value!.Source!)
            ).Validate(right, row.Id + ".right");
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
        }

        private async ValueTask ExecuteModule(
            WorkflowRow row,
            TypedWorkflow typed,
            string text,
            BlockDescriptor descriptor
        )
        {
            if (graph.UsesExplicitScheduling && block.Operation != null && block is ModuleActivity)
            {
                await block.StartOperation(c, row, text);
                return;
            }
            if (block is ITypedModuleActivity native)
            {
                JsonElement input = typed.ResolveValue(row.Value!, values);
                typed.Input(row)!.Validate(input, row.Id + ".input");
                db.VisitInput(c.Id, "input", input.GetRawText());
                (JsonElement value, string? outcome) = await native.InvokeValue(c, input);
                if (!descriptor.Exits.Contains(outcome))
                    throw new InvalidDataException("Invalid activity outcome.");
                await Follow(c, row, value.GetRawText(), [outcome]);
                return;
            }
            if (block is DynamicModuleActivity module)
            {
                await InvokeDynamic(row, typed, text, descriptor, module);
                return;
            }
            if (WorkflowDesign.Human(row.Kind))
            {
                await Ask(row, text);
                return;
            }
            if (row.Kind is "Parallel" or "Join" or "Merge")
            {
                await Follow(
                    c,
                    row,
                    "null",
                    row.Kind == "Parallel" ? WorkflowDesign.Ports(row) : ["done"]
                );
                return;
            }
            throw new InvalidOperationException("Unsupported typed workflow activity.");
        }

        private async ValueTask InvokeDynamic(
            WorkflowRow row,
            TypedWorkflow typed,
            string text,
            BlockDescriptor descriptor,
            DynamicModuleActivity module
        )
        {
            (string Output, string Outcome) result = await module.InvokeAsync(c, text);
            bool declared = typed.ProjectsCallableOutcomes(row)
                ? typed.DeclaredOutcomes(row).Any(o => o.Id == result.Outcome)
                : descriptor.Exits.Contains(result.Outcome);
            if (!declared)
                throw new InvalidDataException("invalid_activity_result");
            int limit = typed.Output(row, result.Outcome).ContainsContext
                ? typed.Output(row, result.Outcome).MaximumBytes : 8192;
            if (result.Output.Length > limit)
                throw new InvalidDataException("invalid_activity_result");
            await Follow(c, row, result.Output, [result.Outcome]);
        }

        private async ValueTask Ask(WorkflowRow row, string text)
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
            db.StageQuestion(run, c.Id, row.Id, row.Kind, row.Title, text, options);
            c.CreateBookmark(block.Resume);
        }
    }

    private sealed class VisitPreparation(
        ActivityExecutionContext c,
        IBlockState db,
        WorkflowDesign graph,
        string run,
        OperationalLookup values
    )
    {
        internal async ValueTask<WorkflowRow?> Resolve(WorkflowRow row)
        {
            if (!graph.UsesExplicitScheduling || row.Kind is "Race" or "Wait for settlement")
                return row;
            BoundInputs inputs = Inputs(c, graph, row, values);
            ReportContributions(row, inputs);
            if (inputs.Value is OperationalFailure failure)
            {
                if (row.RecoveryInput != null && inputs.Contributions.All(
                    p => p.Id == "value" || p.Id.StartsWith("value:", StringComparison.Ordinal)
                        || p.Id.StartsWith("execution.", StringComparison.Ordinal)
                ))
                    return Recover(c, graph, row, failure);
                await Propagate(c, row, failure);
                return null;
            }
            if (inputs.Value is OperationalCancelled cancelled)
            {
                await Propagate(c, row, cancelled);
                return null;
            }
            return row;
        }

        private void ReportContributions(WorkflowRow row, BoundInputs inputs)
        {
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
        }

        internal BlockDescriptor Authorize(WorkflowRow row)
        {
            BlockDescriptor descriptor = c.GetRequiredService<Catalog>().Activities[row.Kind];
            if (!c.GetRequiredService<Catalog>().Grants(descriptor))
                throw new InvalidOperationException("activity_grant_denied");
            if (descriptor.GrantType != null)
                c.GetRequiredService<IResourceUse>().RecordResource(
                    run,
                    c.GetRequiredService<Catalog>().Resources.Single(
                    r => r.Type == descriptor.GrantType && r.Id == descriptor.GrantId
                )
                );
            return descriptor;
        }

        internal void Configure(ref WorkflowRow row, TypedWorkflow typed)
        {
            if (c.GetProperty<string>("configuredRow") == null &&
                (row.InferenceSettings is { Count: > 0 } || row.ToolArguments is { Count: > 0 }))
            {
                row = typed.ConfigureOperational(row, values);
                c.GetRequiredService<Catalog>().Secrets.Reject(
                    JsonSerializer.Serialize(row, WorkflowDesign.Json)
                );
                c.SetProperty("configuredRow", JsonSerializer.Serialize(row, WorkflowDesign.Json));
            }
            if (graph.UsesExplicitScheduling)
                c.SetProperty("configuredRow", JsonSerializer.Serialize(row, WorkflowDesign.Json));
        }
    }
}

file sealed class VisitInput(
    ActivityExecutionContext c,
    IBlockState db,
    WorkflowRow row,
    TypedWorkflow typed,
    OperationalLookup values
)
{
    internal string Read()
    {
        string text = row.Text;
        string value;
        string? evidence = null;
        if (row.Value == null)
            value = WorkflowDesign.Human(row.Kind)
            ? typed.ResolveValue(
                new ValueBinding("template", JsonSerializer.SerializeToElement(text)),
                values
            ).GetString()! : text;
        else
        {
            JsonElement input = typed.ResolveValue(row.Value, values);
            typed.Input(row)?.Validate(input, row.Id + ".input");
            evidence = input.GetRawText();
            value = Encode(input);
            if (value.Length > (typed.Input(row)?.ContainsContext == true
                ? typed.Input(row)!.MaximumBytes : 8192))
                throw new InvalidDataException("Activity input exceeds size limit.");
        }
        db.VisitInput(c.Id, "input", evidence ?? JsonSerializer.Serialize(value));
        if (row.Kind == "Condition" && text == (row.Operand ?? ""))
            db.VisitInput(c.Id, "operand", value);
        return value;
    }

    private string Encode(JsonElement input)
    {
        if (row.Kind == "Call workflow" && c.GetRequiredService<Catalog>().TryCallable(
            row.Tools![0],
            out CallableWorkflow? callable
        ))
            return callable.Input.Encode(input);
        bool human = WorkflowDesign.Human(row.Kind);
        bool managed = row.Kind is "Managed Agent" or "Managed Inference" or "Intelligent Dispatch";
        return human || managed ? input.GetString()! : input.GetRawText();
    }
}
