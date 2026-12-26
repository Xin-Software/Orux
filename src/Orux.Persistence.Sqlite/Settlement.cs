using System.Text.Json;
using Orux.Core;
using static Orux.Persistence.Sqlite.BeliefCommands;
using static Orux.Persistence.Sqlite.BrainConfiguration;
using static Orux.Persistence.Sqlite.BrainInbox;
using static Orux.Persistence.Sqlite.RunCommands;

namespace Orux.Persistence.Sqlite;

internal sealed class Settlement(
    SqliteWriteContext writer,
    RunCommands runs,
    ProcedureCommands learning,
    BeliefCommands beliefs,
    GrantCommands grants,
    DispositionCommands brain,
    DecisionJournal journal,
    ToolCommands tools,
    ExecutionLimits limits)
{
    internal bool SettleBrain(BrainReceipt pending)
    {
        Run run = runs.Get("local", pending.RunId!);
        if (!IsTerminal(run.State) || learning.PublishingProcedure(run.RunId))
            return false;
        if (!grants.GrantCurrent(EventGrant(pending.EventId)))
        {
            RejectBrainEvent(pending.EventId, "unauthorized");
            return true;
        }
        string? reply = run.Result is { ValueKind: JsonValueKind.String } text
            ? text.GetString() : null;
        if (journal.RecoverDecision(pending, run) is string saved)
            return SettleDecision(pending, run, saved);
        if (run.State == "failed" && tools.AwaitAllowance(pending, run))
            return true;
        if (run.State != "completed" || string.IsNullOrWhiteSpace(reply))
        {
            RejectBrainEvent(pending.EventId, run.State);
            return true;
        }
        if (IsLearning(pending.EventId))
            return beliefs.SaveCandidate(pending.EventId, reply);
        BrainDisposition disposition = BrainDisposition.Read(reply);
        if (disposition.State == "failed")
        {
            RejectBrainEvent(pending.EventId, disposition.Reason!, retry: false);
            return true;
        }
        if (disposition.State == "deferred")
            CheckDeferral(pending.EventId);
        return brain.CommitDisposition(pending, run, disposition);
    }

    private bool SettleDecision(BrainReceipt item, Run run, string saved)
    {
        try
        {
            return brain.CommitDisposition(item, run, BrainDisposition.Read(saved));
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

    private void CheckDeferral(string id)
    {
        if (EventGrant(id) != null)
            throw new ApiError(403, "grant_deferral_forbidden");
        if (limits.Weekly is { Operating: true } && IsOperatorEvent(id))
            return;
        if (Convert.ToInt32(
            writer.Brain.BrainInbox.GetAttemptsByEvent(id)) >= 3)
            throw new ApiError(409, "deferral_limit");
    }

    private bool RetryReview(string id, string reason) =>
        IsReview(id) && writer.Brain.BrainInbox.UpdateRetryReview(
                            id,
                            reason,
                            DateTimeOffset.UtcNow.AddSeconds(2).ToString("O")) == 1;

    internal void RejectBrainEvent(string? id, string reason, bool retry = true) =>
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
                BrainConfig config = writer.Brain.RequireBrain();
                if (!IsOperatorEvent(id))
                    return 0;
                int failures = config.Failures + 1;
                return writer.Brain.StoreBrain(
                    config with
                    {
                        Failures = failures,
                        Enabled = config.Enabled && failures < 3 && !uncertain,
                    });
            });
}
