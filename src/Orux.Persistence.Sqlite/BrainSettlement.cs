using System.Text.Json;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    private void WakeDeferred()
    {
        const string due = "state='deferred' AND wake<=$0";
        string now = Now();
        if (writer.Scalar("SELECT 1 FROM brain_inbox WHERE " + due + " LIMIT 1", now) == null)
            return;
        writer.Write(
            () => writer.Exec(
                "UPDATE brain_inbox SET state='queued',run=NULL,wake=NULL WHERE " + due,
                now
            )
        );
    }

    // Only a workflow that explicitly checkpoints a handled decision opts into fallback.
    internal void CheckpointDecision(BrainReceipt item, string decision) => writer.Write(
        () => SaveDecision(item, decision)
    );

    private bool SaveDecision(BrainReceipt item, string decision)
    {
        Catalog.Secrets.Reject(decision);
        if (Ambiguous(item.RunId!))
            throw new ApiError(409, "unsettled_action");
        writer.Exec(
            """
            INSERT OR IGNORE INTO brain_decisions
            SELECT run,$2 FROM brain_inbox WHERE event=$0 AND run=$1 AND state='running'
            """,
            item.EventId,
            item.RunId,
            decision
        );
        if (Decision(item) != decision)
            throw new ApiError(409, "decision_conflict");
        return true;
    }

    private string? Decision(BrainReceipt item) =>
        writer.Scalar("SELECT decision FROM brain_decisions WHERE run=$0", item.RunId) as string;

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
        string? reply = run.TypedResult.ValueKind == JsonValueKind.String
            ? run.TypedResult.GetString() : null;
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
        List<string?> blocks = writer.Rows(
            "SELECT block FROM attempts WHERE run=$0 AND state!='settled'",
            row => Text(row, 0),
            run.RunId
        );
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
                () => writer.Exec(
                    """
                    UPDATE brain_inbox SET state='deferred',reason='attention_capacity'
                    WHERE event=$0 AND run=$1
                    """,
                    item.EventId,
                    run.RunId
                )
            );
            return true;
        }
    }

    private void CapacityChanged() =>
        writer.Exec(
            """
            UPDATE brain_inbox SET reason='capacity_changed'
            WHERE state='deferred' AND reason='attention_capacity' AND wake IS NULL
            """
        );

    private void CheckDeferral(string id)
    {
        if (EventGrant(id) != null)
            throw new ApiError(403, "grant_deferral_forbidden");
        if (Limits.Weekly is { Operating: true } && IsOperatorEvent(id))
        {
            // A worker yield must not renew the original active-time lease.
            if (writer.Scalar(
                """
                SELECT 1 FROM (
                    SELECT sum(max(0,julianday(r.updated)-julianday(r.created))) * 86400 AS used
                    FROM brain_origins b JOIN runs r ON b.run=r.id WHERE b.event=$0
                ) WHERE used >= $1
                """,
                id,
                Limits.RunAgeSeconds
            ) != null)
                throw new ApiError(409, "workflow_timeout");
            return;
        }
        if (Convert.ToInt32(
            writer.Scalar("SELECT attempts FROM brain_inbox WHERE event=$0", id)
        ) >= 3)
            throw new ApiError(409, "deferral_limit");
    }

    private void ApplyCommitments(BrainReceipt pending, BrainDisposition disposition)
    {
        if (disposition.State == "handled" && Remember(pending.EventId))
            WriteMemory("local", pending.RunId!, pending.Text, 0);
        SettlePromise(pending, disposition);
    }

    private bool CommitDisposition(BrainReceipt pending, Run run, BrainDisposition disposition) =>
        writer.Write(
            () =>
            {
                writer.Exec(
                    """
                    UPDATE brain_inbox SET state=$0,reply=$1,reason=$2,wake=$3 WHERE event=$4
                    """,
                    disposition.State,
                    disposition.Reply,
                    disposition.Reason,
                    disposition.Wake,
                    pending.EventId
                );
                BrainConfig config = RequireBrain();
                if (disposition.Reply is { } answer && RetainEpisode(pending, run, config))
                    RecordEpisode(pending, answer, run.State == "completed");
                if (!ProcedureCommitted(run.RunId))
                    ApplyCommitments(pending, disposition);
                OfferExperience(pending, disposition);
                writer.Exec("DELETE FROM brain_decisions WHERE run=$0", run.RunId);
                if (IsOperatorEvent(pending.EventId) && config.Active.SessionId == run.SessionId)
                    StoreBrain(config with { Failures = 0 });
                return true;
            }
        );

    private bool RetainEpisode(BrainReceipt item, Run run, BrainConfig config)
    {
        if (EventGrant(item.EventId) != null)
            return false;
        if (config.RequiresRecall(run.WorkflowVersion))
            return true;
        return writer.Scalar(
            "SELECT 1 FROM focus_pins WHERE event=$0 AND selected_run=$1",
            item.EventId,
            run.RunId
        ) != null;
    }

    private bool RetryReview(string id, string reason) =>
        IsReview(id) && writer.Exec(
            """
            UPDATE brain_inbox SET state='deferred',reason=$1,wake=$2
            WHERE event=$0 AND state='running' AND attempts<3
            """,
            id,
            reason,
            DateTimeOffset.UtcNow.AddSeconds(2).ToString("O")
        ) == 1;

    internal void RejectBrainEvent(string? id, string reason, bool retry = true) =>
        writer.Write(
            () =>
            {
                id ??= writer.Scalar(
                    "SELECT event FROM brain_inbox WHERE state='running' LIMIT 1"
                ) as string ?? writer.Scalar(NextQueuedEvent) as string;
                if (id == null)
                    return 0;
                bool uncertain = retry && reason is "interrupted" or "uncertain";
                bool checkpoint = writer.Scalar(
                    "SELECT 1 FROM brain_decisions JOIN brain_inbox USING(run) WHERE event=$0",
                    id
                ) != null;
                if (retry && !uncertain && !checkpoint && RetryReview(id, reason))
                    return 1;
                if (writer.Exec(
                    """
                    UPDATE brain_inbox SET state=$0,reason=$1 WHERE event=$2
                    AND (state IN ('running','queued') OR
                        (state='deferred' AND wake IS NULL AND reason='capacity_changed'))
                    """,
                    uncertain ? "uncertain" : "failed",
                    reason,
                    id
                ) == 0)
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
                    }
                );
            }
        );
}
