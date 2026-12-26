using Orux.Application;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed class DecisionJournal(
    SqliteWriteContext writer,
    Catalog Catalog,
    SqliteRunLifecycle Runs,
    SqliteSessions Sessions,
    ExecutionRecovery ExecutionRecovery,
    Func<PromiseLedger> getCommitments,
    ProcedureAuthority Procedures,
    BrainInbox Inbox)
{
    private PromiseLedger PromiseLedger => getCommitments();

    internal bool SaveDecision(BrainReceipt item, string decision)
    {
        Catalog.Secrets.Reject(decision);
        if (Runs.Ambiguous(item.RunId!))
            throw new ApiError(409, "unsettled_action");
        writer.Brain.BrainOrigins.InsertSaveDecision(item.EventId, item.RunId, decision);
        if (Decision(item) != decision)
            throw new ApiError(409, "decision_conflict");
        return true;
    }

    internal string? Decision(BrainReceipt item) =>
        writer.Brain.BrainOrigins.GetDecisionByRun(item.RunId) as string;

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
        List<string?> blocks = writer.Usage.Attempts.CanRecoverDecision(run.RunId);
        if (blocks is not [string block] || Catalog.DesignFor(run.WorkflowVersion)?
            .Rows.SingleOrDefault(r => r.Id == block)?.Kind != "Managed Inference")
            return false;
        if (Sessions.BlockingRun("local", run.SessionId) == run.RunId)
            Sessions.ContinueSession("local", run.SessionId, run.RunId);
        return true;
    }

    internal void CapacityChanged() =>
        writer.Brain.BrainInbox.UpdateCapacityChanged();

    internal void ApplyCommitments(BrainReceipt pending, BrainDisposition disposition)
    {
        if (disposition.State == "handled" && Inbox.Remember(pending.EventId))
            writer.Memory.Save("local", pending.RunId!, pending.Text, 0);
        PromiseLedger.SettlePromise(pending, disposition);
    }

    internal string? RecoverDecision(BrainReceipt pending, Run run) =>
        Decision(pending) is string saved && CanRecoverDecision(run) ? saved : null;
}

internal sealed record CheckpointDecisionCommand(
    BrainReceipt Item,
    string Decision)
    : ICommand<bool>;

internal sealed class CheckpointDecisionHandler(DecisionJournal ledger)
    : CommandHandler<CheckpointDecisionCommand, bool>
{
    /// <inheritdoc />
    protected override bool Execute(CheckpointDecisionCommand message)
    {
        return ledger.SaveDecision(message.Item, message.Decision);
    }
}
