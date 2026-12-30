using Orux.Core;

namespace Orux.Application.Ledger;

internal sealed class DecisionRecovery(
    IUsageReader usageData,
    Catalog Catalog,
    ICommandBus commands,
    ExecutionRecovery ExecutionRecovery,
    DecisionJournal decisionJournal,
    SessionManagement sessionManagement,
    ProcedureAuthorityReader authorityReader)
{
    private bool CanRecoverDecision(Run run)
    {
        if (ExecutionRecovery.AmbiguousEffects(run.RunId))
            return false;
        if (run.State == "completed" && authorityReader.ProcedureCommitted(run.RunId))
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
        if (sessionManagement.BlockingRun("local", run.SessionId) == run.RunId)
            _ = commands.Send<ContinueSessionCommand, Run>(
                new("local", run.SessionId, run.RunId)).Require();
        return true;
    }

    internal string? RecoverDecision(BrainReceipt pending, Run run) =>
        decisionJournal.Decision(pending) is string saved && CanRecoverDecision(run) ? saved : null;
}
