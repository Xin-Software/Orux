using Orux.Core;

namespace Orux.Application.Ledger;

internal sealed class DecisionJournal(
    IBrainStore brainData,
    IMemoryStore memoryData,
    IUsageReader usageData,
    Catalog Catalog,
    LedgerRunLifecycle Runs,
    LedgerSessions Sessions,
    ExecutionRecovery ExecutionRecovery,
    PromiseLedger PromiseLedger,
    ProcedureAuthority Procedures,
    BrainInbox Inbox)
{

    internal bool SaveDecision(BrainReceipt item, string decision)
    {
        Catalog.Secrets.Reject(decision);
        if (Runs.Ambiguous(item.RunId!))
            throw new ApiError(409, "unsettled_action");
        brainData.SaveDecision(item.EventId, item.RunId, decision);
        if (Decision(item) != decision)
            throw new ApiError(409, "decision_conflict");
        return true;
    }

    internal string? Decision(BrainReceipt item) =>
        brainData.GetDecisionByRun(item.RunId);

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

    internal void CapacityChanged() =>
        brainData.MarkCapacityChanged();

    internal void ApplyCommitments(BrainReceipt pending, BrainDisposition disposition)
    {
        if (disposition.State == "handled" && Inbox.Remember(pending.EventId))
            memoryData.Save("local", pending.RunId!, pending.Text, 0);
        PromiseLedger.SettlePromise(pending, disposition);
    }

    internal string? RecoverDecision(BrainReceipt pending, Run run) =>
        Decision(pending) is string saved && CanRecoverDecision(run) ? saved : null;
}
