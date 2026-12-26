using Orux.Core;
using Orux.Persistence.Sqlite;
using Orux.Workflows;

namespace Orux.Hosting;

/// <summary>Reconciles interrupted workflows.</summary>
public static class Recovery
{
    /// <summary>Reconciles a run with independently verified terminal workflow state.</summary>
    public static Run Reconcile(
        HttpContext context,
        SqliteDatabase db,
        string id,
        Execution execution)
    {
        Run run = db.Runs.Get(Protocol.Owner, id);
        if (run.State is not ("interrupted" or "uncertain"))
            throw new ApiError(
            409,
            "recovery_unavailable");
        execution.ReconcileTerminal(run);
        return db.Runs.Get(Protocol.Owner, id);
    }
}
