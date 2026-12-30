using Orux.Core;

namespace Orux.Application.Ledger;

internal sealed class DecisionRecovery(
    IUsageReader usageData,
    Catalog Catalog,
    LedgerSessions Sessions,
    ExecutionRecovery ExecutionRecovery,
    ProcedureAuthority Procedures,
    DecisionJournal decisionJournal)
{
    private bool CanRecoverDecision(Run run)
    {
        if (ExecutionRecovery.AmbiguousEffects(run.RunId))
            return false;
        if (run.State == "completed" && Procedures.ProcedureCommitted(run.RunId))
            return true;
        if (run.State is "failed" or "interrupted")
            return true;
        if (run.State != "uncertain" || run.SessionId == null)
            return false;
        // Only an unfinished, tool-free inference after the checkpoint can be abandoned.
        // Keep its reservation and uncertain run visible. Never repeat the provider request.
        List<string?> blocks = usageData.CanRecoverDecision(run.RunId);
        if (blocks is not [string block] || Catalog.DesignFor(run.WorkflowVersion)?
            .Rows.SingleOrDefault(r => r.Id == block)?.Kind != "Managed Inference")
            return false;
        if (Sessions.BlockingRun("local", run.SessionId) == run.RunId)
            Sessions.ContinueSession("local", run.SessionId, run.RunId);
        return true;
    }

    internal string? RecoverDecision(BrainReceipt pending, Run run) =>
        decisionJournal.Decision(pending) is string saved && CanRecoverDecision(run) ? saved : null;
}
