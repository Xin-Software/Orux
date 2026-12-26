using System.Text.Json;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    private void WakeDeferred()
    {
        string now = Now();
        if (writer.Brain.BrainInbox.ReadWakeDeferred(now) == null)
            return;
        writer.Write(
            () => writer.Brain.BrainInbox.UpdateWakeDeferred(now));
    }

    // Only a workflow that explicitly checkpoints a handled decision opts into fallback.
    internal void CheckpointDecision(BrainReceipt item, string decision) => writer.Write(
        () => SaveDecision(item, decision));

    private bool SaveDecision(BrainReceipt item, string decision)
    {
        Catalog.Secrets.Reject(decision);
        if (Ambiguous(item.RunId!))
            throw new ApiError(409, "unsettled_action");
        writer.Brain.BrainOrigins.InsertSaveDecision(item.EventId, item.RunId, decision);
        if (Decision(item) != decision)
            throw new ApiError(409, "decision_conflict");
        return true;
    }

    private string? Decision(BrainReceipt item) =>
        writer.Brain.BrainOrigins.GetDecisionByRun(item.RunId) as string;

    private bool SettleBrain(BrainReceipt pending)
    {
        Run run = Get("local", pending.RunId!);
        if (!IsTerminal(run.State) || PublishingProcedure(run.RunId))
            return false;
        if (!GrantCurrent(EventGrant(pending.EventId)))
        {
            RejectBrainEvent(pending.EventId, "unauthorized");
            return true;
        }
        string? reply = run.Result is { ValueKind: JsonValueKind.String } text
            ? text.GetString() : null;
        if (Decision(pending) is string saved && CanRecoverDecision(run))
            return SettleDecision(pending, run, saved);
        if (run.State == "failed" && AwaitAllowance(pending, run))
            return true;
        if (run.State != "completed" || string.IsNullOrWhiteSpace(reply))
        {
            RejectBrainEvent(pending.EventId, run.State);
            return true;
        }
        if (IsLearning(pending.EventId))
            return SaveCandidate(pending.EventId, reply);
        BrainDisposition disposition = BrainDisposition.Read(reply);
        if (disposition.State == "failed")
        {
            RejectBrainEvent(pending.EventId, disposition.Reason!, retry: false);
            return true;
        }
        if (disposition.State == "deferred")
            CheckDeferral(pending.EventId);
        return CommitDisposition(pending, run, disposition);
    }

    private bool CanRecoverDecision(Run run)
    {
        if (AmbiguousEffects(run.RunId))
            return false;
        if (run.State == "completed" && ProcedureCommitted(run.RunId))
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
        if (BlockingRun("local", run.SessionId) == run.RunId)
            ContinueSession("local", run.SessionId, run.RunId);
        return true;
    }

    private bool SettleDecision(BrainReceipt item, Run run, string saved)
    {
        try
        {
            return CommitDisposition(item, run, BrainDisposition.Read(saved));
        }
        catch (ApiError error)
        {
            if (error.Message != "attention_capacity")
            {
                RejectBrainEvent(item.EventId, error.Message);
                return true;
            }
            // Leave the decision intact. A change in capacity retries settlement only.
            writer.Write(
                () => writer.Brain.BrainInbox.UpdateSettleDecision(item.EventId, run.RunId));
            return true;
        }
    }

    private void CapacityChanged() =>
        writer.Brain.BrainInbox.UpdateCapacityChanged();

    private void CheckDeferral(string id)
    {
        if (EventGrant(id) != null)
            throw new ApiError(403, "grant_deferral_forbidden");
        if (Limits.Weekly is { Operating: true } && IsOperatorEvent(id))
            return;
        if (Convert.ToInt32(
            writer.Brain.BrainInbox.GetAttemptsByEvent(id)) >= 3)
            throw new ApiError(409, "deferral_limit");
    }

    private void ApplyCommitments(BrainReceipt pending, BrainDisposition disposition)
    {
        if (disposition.State == "handled" && Remember(pending.EventId))
            writer.Memory.Save("local", pending.RunId!, pending.Text, 0);
        commitments.SettlePromise(pending, disposition);
    }

    private bool CommitDisposition(BrainReceipt pending, Run run, BrainDisposition disposition) =>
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
                    RecordEpisode(pending, answer, run.State == "completed");
                if (disposition.State == "handled" && disposition.Reply != null
                    && config.Settings.HistoryLimit > 0 && IsOperatorEvent(pending.EventId))
                    RecordDialogue(pending, run.WorkflowVersion);
                Conversation.CommitCheckpoint(pending);
                if (!ProcedureCommitted(run.RunId))
                    ApplyCommitments(pending, disposition);
                if (disposition.State == "deferred")
                    CheckOperatingLease(run.RunId);
                OfferExperience(pending, disposition);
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

    private bool RetryReview(string id, string reason) =>
        IsReview(id) && writer.Brain.BrainInbox.UpdateRetryReview(
                            id,
                            reason,
                            DateTimeOffset.UtcNow.AddSeconds(2).ToString("O")) == 1;

    private void RejectBrainEvent(string? id, string reason, bool retry = true) =>
        writer.Write(
            () =>
            {
                id ??= writer.Brain.BrainInbox.ReadRejectBrainEventEvent() as string
                        ?? writer.Brain.BrainInbox.ReadRejectBrainEvent() as string;
                if (id == null)
                    return 0;
                bool uncertain = retry && reason is "interrupted" or "uncertain";
                bool checkpoint = writer.Brain.BrainOrigins.ReadRejectBrainEvent(id) != null;
                if (retry && !uncertain && !checkpoint && RetryReview(id, reason))
                    return 1;
                if (writer.Brain.BrainInbox.UpdateRejectBrainEvent(
                        uncertain ? "uncertain" : "failed",
                        reason,
                        id) == 0)
                    return 0;
                BrainConfig config = RequireBrain();
                if (!IsOperatorEvent(id))
                    return 0;
                int failures = config.Failures + 1;
                return StoreBrain(
                    config with
                    {
                        Failures = failures,
                        Enabled = config.Enabled && failures < 3 && !uncertain,
                    });
            });
}
