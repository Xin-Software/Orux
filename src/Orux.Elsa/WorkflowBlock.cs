using System.Text.Json;
using Elsa.Extensions;
using Elsa.Workflows;
using Elsa.Workflows.Attributes;
using Elsa.Workflows.Models;
using Orux.Core;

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
        if (
            graph.UsesExplicitScheduling
            && (row.Id == graph.Start || row.Kind == "Parallel")
            && db.SessionBoundary(run, row.Id) is { } schemaError
        )
        {
            await Fail(c, row, schemaError, "session_schema", schemaError);
            return;
        }
        OperationalLookup values = WorkflowValues.ReadOperational(c);
        try
        {
            var visit = new VisitPreparation(c, db, graph, run, values);
            WorkflowRow? ready = await visit.Resolve(row);
            if (ready == null)
                return;
            row = ready;
            if (row.Kind == "Join" && db.SessionBoundary(run, row.Id) is { } conflict)
            {
                await Fail(c, row, conflict, "session_conflict", conflict);
                return;
            }

            var typed = new TypedWorkflow(graph, c.GetRequiredService<Catalog>());
            visit.Configure(ref row, typed);
            BlockDescriptor descriptor = visit.Authorize(row);
            await new BlockVisit(this, c, db, graph, run, values).Execute(row, typed, descriptor);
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
            await Propagate(context, row, cancelled);
        else if (
            context
                .GetRequiredService<IBlockState>()
                .SessionBoundary(context.ExecutionRunId(), row.Id) is
            { } conflict
        )
            await Fail(context, row, conflict, "session_conflict", conflict);
        else
            await Follow(context, row, "null", ["done"]);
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
        if (graph.UsesExplicitScheduling)
            ValidateExits(row, exits);
        output = EncodeOutput(row, output, exits);
        JsonElement element = JsonSerializer.Deserialize<JsonElement>(output);
        foreach (string exit in exits)
            typed.Output(row, exit).Validate(element, row.Id + "." + exit, Capacity.Current);
        catalog.Secrets.Reject(output);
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
                CompleteReturn(c, db, run, row, output, typed, catalog);
            }
            else
                db.RouteInput(run, row.Id, route.To!, "", route.Grants, false);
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

    private static void ValidateExits(WorkflowRow row, string[] exits)
    {
        if (exits.Any(
            exit => exit is "operational" or "failed"
            || !row.Routes.Any(r => r.Id == exit)
        ))
            throw new InvalidOperationException(
                "An activity cannot publish success on an operational or undeclared outcome."
            );
        if (exits.Distinct().Count() != exits.Length ||
            (row.Kind == "Parallel"
                ? !exits.ToHashSet().SetEquals(
                    row.Routes.Where(r => r.Id is not ("failed" or "operational")).Select(r => r.Id)
                )
                : exits.Length != 1))
            throw new InvalidDataException(
                "Only Parallel may activate multiple execution outcomes."
            );
    }

    private static string EncodeOutput(WorkflowRow row, string output, string[] exits) =>
        row.Kind switch
        {
            "Parallel" => "null",
            "Confirmation" => exits.Single() == "approve" ? "true" : "false",
            "Choice" => row.Routes.Single(r => r.Id == exits.Single())
                .Output?.Value.GetRawText()
                ?? throw new InvalidDataException("Missing Choice output value."),
            "Text input"
            or "Delegate workflow"
            or "Managed Agent"
            or "Managed Inference" when row.ResponseSchema == null => JsonSerializer.Serialize(
                output
            ),
            _ => output,
        };
    private static void CompleteReturn(
        ActivityExecutionContext c,
        IBlockState db,
        string run,
        WorkflowRow row,
        string output,
        TypedWorkflow typed,
        Catalog catalog
    )
    {
        if (row.Kind != "Return")
            throw new InvalidOperationException(
            "Only Return completes a workflow."
        );
        JsonElement returned = JsonSerializer.Deserialize<JsonElement>(output);
        typed.ReturnContract(row).Validate(returned, row.Id + ".return", Capacity.Current);
        catalog.Secrets.Reject(output);

        db.SetReply(run, c.Id, row.Outcome);
        c.WorkflowExecutionContext.Output["result"] = returned;
    }
}
