using Orux.Core;
using Orux.Persistence.Sqlite;
using Orux.Workflows;
using Elsa.Workflows.Management;
using Elsa.Workflows.Runtime;

namespace Orux.Hosting;

/// <summary>Reconciles interrupted workflows.</summary>
public static class Recovery
{
    /// <summary>Reconciles a run with independently verified terminal workflow state.</summary>
    public static async Task<Run> Reconcile(
        HttpContext context,
        RunStore db,
        string id,
        Execution execution,
        IWorkflowRuntime runtime,
        IWorkflowInstanceStore instances
    )
    {
        Run run = db.Get(Protocol.Owner, id);
        if (run.State is not ("interrupted" or "uncertain"))
            throw new ApiError(
            409,
            "recovery_unavailable"
        );
        await execution.ReconcileTerminal(run, instances, runtime, context.RequestAborted);
        return db.Get(Protocol.Owner, id);
    }
}
