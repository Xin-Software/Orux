using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class BrainOperations
{
    // Only a workflow that explicitly checkpoints a handled decision opts into fallback.
    internal void CheckpointDecision(BrainReceipt item, string decision) => writer.Write(
        () => SaveDecision(item, decision));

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
        if (services.ExecutionRecovery.AmbiguousEffects(run.RunId))
            return false;
        if (run.State == "completed" && Learning.ProcedureCommitted(run.RunId))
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
        if (disposition.State == "handled" && Remember(pending.EventId))
            writer.Memory.Save("local", pending.RunId!, pending.Text, 0);
        services.Commitments.SettlePromise(pending, disposition);
    }

    internal bool CommitDisposition(BrainReceipt pending, Run run, BrainDisposition disposition) =>
        writer.Write(
            () =>
            {
                writer.Brain.BrainInbox.UpdateCommitDisposition(
                    disposition.State,
                    disposition.Reply,
                    disposition.Reason,
                    disposition.Wake,
                    pending.EventId);
                BrainConfig config = RequireBrain();
                if (disposition.Reply is { } answer && RetainEpisode(pending, run))
                    Attention.RecordEpisode(pending, answer, run.State == "completed");
                if (disposition.State == "handled" && disposition.Reply != null
                    && config.Settings.HistoryLimit > 0 && IsOperatorEvent(pending.EventId))
                    Attention.RecordDialogue(pending, run.WorkflowVersion);
                Conversation.CommitCheckpoint(pending);
                if (!Learning.ProcedureCommitted(run.RunId))
                    ApplyCommitments(pending, disposition);
                if (disposition.State == "deferred")
                    Attention.CheckOperatingLease(run.RunId);
                Discovery.OfferExperience(pending, disposition);
                writer.Brain.BrainOrigins.DeleteCommitDisposition(run.RunId);
                if (IsOperatorEvent(pending.EventId) && config.Active.SessionId == run.SessionId)
                    StoreBrain(config with { Failures = 0 });
                return true;
            });

    private bool RetainEpisode(BrainReceipt item, Run run)
    {
        if (EventGrant(item.EventId) != null)
            return false;
        return writer.Conversation.FocusPins.ReadRetainEpisode(item.EventId, run.RunId) != null;
    }

    internal string? RecoverDecision(BrainReceipt pending, Run run) =>
        Decision(pending) is string saved && CanRecoverDecision(run) ? saved : null;
}
