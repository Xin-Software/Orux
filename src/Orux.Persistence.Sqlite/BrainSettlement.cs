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

    private bool SettleBrain(BrainReceipt pending)
    {
        Run run = Get("local", pending.RunId!);
        if (!IsTerminal(run.State))
            return false;
        if (!GrantCurrent(EventGrant(pending.EventId)))
        {
            RejectBrainEvent(pending.EventId, "unauthorized");
            return true;
        }
        string? reply = run.TypedResult.ValueKind == JsonValueKind.String
            ? run.TypedResult.GetString() : null;
        if (run.State != "completed" || string.IsNullOrWhiteSpace(reply))
        {
            RejectBrainEvent(pending.EventId, run.State);
            return true;
        }
        if (IsLearning(pending.EventId))
            return SaveCandidate(pending.EventId, reply);
        BrainDisposition disposition = BrainDisposition.Read(reply);
        if (disposition.State == "deferred")
            CheckDeferral(pending.EventId);
        return CommitDisposition(pending, run, disposition);
    }

    private void CheckDeferral(string id)
    {
        if (EventGrant(id) != null)
            throw new ApiError(403, "grant_deferral_forbidden");
        if (Convert.ToInt32(
            writer.Scalar("SELECT attempts FROM brain_inbox WHERE event=$0", id)
        ) >= 3)
            throw new ApiError(409, "deferral_limit");
    }

    private bool CommitDisposition(BrainReceipt pending, Run run, BrainDisposition disposition) =>
        writer.Write(
            () =>
            {
                if (disposition.State == "handled" && Remember(pending.EventId))
                    WriteMemory("local", run.RunId, pending.Text, 0);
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
                    RecordEpisode(pending, answer);
                SettlePromise(pending, disposition);
                if (IsOperatorEvent(pending.EventId) && config.Active.SessionId == run.SessionId)
                    StoreBrain(config with { Failures = 0 });
                return true;
            }
        );

    private bool RetainEpisode(BrainReceipt item, Run run, BrainConfig config)
    {
        if (EventGrant(item.EventId) != null)
            return false;
        if (!config.ExplicitRecall && run.SessionId == config.Default.SessionId)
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

    internal void RejectBrainEvent(string? id, string reason) =>
        writer.Write(
            () =>
            {
                id ??= writer.Scalar(
                    "SELECT event FROM brain_inbox WHERE state='running' LIMIT 1"
                ) as string ?? writer.Scalar(NextQueuedEvent) as string;
                if (id == null)
                    return 0;
                bool uncertain = reason is "interrupted" or "uncertain";
                if (!uncertain && RetryReview(id, reason))
                    return 1;
                if (writer.Exec(
                    """
                    UPDATE brain_inbox SET state=$0,reason=$1 WHERE event=$2
                    AND state IN ('running','queued')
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
