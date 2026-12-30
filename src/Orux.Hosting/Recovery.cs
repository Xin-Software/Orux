using Orux.Application;
using Orux.Core;
using Orux.Workflows;

namespace Orux.Hosting;

/// <summary>Reconciles interrupted workflows.</summary>
public static class Recovery
{
    /// <summary>Reconciles a run with independently verified terminal workflow state.</summary>
    public static Run Reconcile(
        HttpContext context,
        IQueryBus queries,
        string id,
        Execution execution)
    {
        Run run = queries.Get<GetRunQuery, Run>(new(Protocol.Owner, id)).Require();
        if (run.State is not ("interrupted" or "uncertain"))
            throw new ApiError(
            409,
            "recovery_unavailable");
        execution.ReconcileTerminal(run);
        return queries.Get<GetRunQuery, Run>(new(Protocol.Owner, id)).Require();
    }
}
