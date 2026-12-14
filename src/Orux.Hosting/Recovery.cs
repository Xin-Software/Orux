using Orux.Core;
using Orux.Persistence.Sqlite;
using Elsa.Workflows;
using Elsa.Workflows.Management;
using Elsa.Workflows.Management.Filters;
using Elsa.Workflows.Runtime;
using Elsa.Workflows.State;

namespace Orux.Hosting;

/// <summary>Exposes workflow inspection and reconciliation for operators.</summary>
public static class Recovery
{
    /// <summary>Returns the run details available to an authorized operator.</summary>
    public static Run Inspect(HttpContext context, RunStore db, string id)
    {
        if (!Protocol.Principal(context).IsOperator)
            throw new ApiError(403, "operator_required");
        return db.InspectForOperator(id);
    }

    /// <summary>Reconciles a run with independently verified terminal workflow state.</summary>
    public static async Task<Run> Reconcile(
        HttpContext context,
        RunStore db,
        string id,
        IWorkflowRuntime runtime,
        IWorkflowInstanceStore instances
    )
    {
        Run run = Inspect(context, db, id);
        if (run.State is not ("interrupted" or "uncertain"))
            throw new ApiError(
            409,
            "recovery_unavailable"
        );
        if (db.Ambiguous(id) || !db.PolicyCurrent(run) ||
            await instances.FindAsync(
                new WorkflowInstanceFilter { Id = id },
                context.RequestAborted
            ) == null)
            throw new ApiError(409, "independent_evidence_required");
        IWorkflowClient client = await runtime.CreateClientAsync(id);
        WorkflowState state = await client.ExportStateAsync(context.RequestAborted);
        if (state.DefinitionVersionId != run.WorkflowVersion)
            throw new ApiError(
            409,
            "version_mismatch"
        );
        ObserveTerminalState(db, run, state);
        return db.InspectForOperator(id);
    }

    private static void ObserveTerminalState(RunStore db, Run run, WorkflowState state)
    {
        switch (state.SubStatus)
        {
            case WorkflowSubStatus.Cancelled:
                db.Observe(run, "cancelled");
                break;
            case WorkflowSubStatus.Faulted:
                db.Observe(run, "failed");
                break;
            case WorkflowSubStatus.Finished when !state.Output.ContainsKey(
                "operation"
            ) && state.Output.TryGetValue(
                "result",
                out object? result
            ):
                // A lost agent checkpoint cannot safely advance the session's revision.
                if (run.SessionId != null)
                    throw new ApiError(409, "session_recovery_required");
                db.Observe(run, "completed", System.Text.Json.JsonSerializer.Serialize(result));
                break;
            case WorkflowSubStatus.Pending:
            case WorkflowSubStatus.Executing:
            case WorkflowSubStatus.Suspended:
            case WorkflowSubStatus.Finished:
            case WorkflowSubStatus.Interrupted:
            case WorkflowSubStatus.Cancelling:
            default:
                throw new ApiError(409, "independent_evidence_required");
        }
    }
}
