using System.Globalization;
using System.Text.Json;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    // A claim and its protected execution are committed by the same admission transaction.
    internal Submission? NextDiscovery()
    {
        lock (writer.Sync)
        {
            if (DiscoveryRevision() is not { } revision)
                return null;
            if (writer.Scalar(
                "SELECT run FROM discovery_items WHERE state='running'"
            ) is string run)
            {
                ReconcileDiscovery(Get("local", run));
                return null;
            }
            if (writer.Scalar(
                """
                SELECT hourly FROM discovery_config WHERE paused=0 AND NOT EXISTS(
                    SELECT 1 FROM brain_inbox WHERE state IN ('queued','running')
                    AND operating_held=0)
                """
            ) is not long limit || Config() is not { Enabled: true })
                return null;
            string? id = EligibleOpportunity(revision);
            if (id == null || !DiscoveryBudgetAvailable((int)limit) || !accounting.CanDiscover(id))
                return null;
            try
            {
                return PrepareDiscovery(AvailableSession(revision), id);
            }
            catch (ApiError error)
            {
                FailDiscovery(DiscoveryPrefix + id, error.Message);
                return null;
            }
        }
    }

    // Leave the blocked execution and its session intact for operator investigation.
    private BrainRevision AvailableSession(BrainRevision current)
    {
        if (BlockingRun("local", current.SessionId) == null)
            return current;
        return writer.Write(
            () =>
            {
                BrainRevision next = PinBrain(current.Workflow, current.Version, "none");
                writer.Exec(
                    "UPDATE discovery_config SET revision=$0",
                    JsonSerializer.Serialize(next)
                );
                return next;
            }
        );
    }

    private static string DiscoveryItem(string activation) =>
        activation[DiscoveryPrefix.Length..].Split('/')[0];

    private string? EligibleOpportunity(BrainRevision revision)
    {
        string? id = writer.Scalar(
            """
            SELECT d.id FROM discovery_items d
            JOIN brain_inbox b ON b.event=d.origin
            WHERE d.state IN ('pending','backlog') AND d.due<=unixepoch()
                AND b.state NOT IN ('queued','running','deferred')
                AND ($1 OR d.reason!='prediction')
                AND ($0 OR EXISTS(SELECT 1 FROM active_admissions
                    WHERE stimulus='discovery:'||d.id))
            ORDER BY due<=unixepoch()-3600 DESC,
                CASE WHEN due<=unixepoch()-3600 THEN due END,
                CASE json_extract(interest,'$.priority')
                    WHEN 'high' THEN 1 WHEN 'low' THEN -1 ELSE 0 END DESC,
                due,d.rowid LIMIT 1
            """,
            accounting.OpenForNewWork(),
            CanReviewExperiments(revision)
        ) as string;
        if (id == null)
            return null;
        if (writer.Scalar(
            """
            SELECT 1 FROM discovery_items d WHERE id=$0 AND
              ((interest IS NOT NULL AND created<unixepoch()-604800)
              OR (reason='finding' AND NOT EXISTS(
                SELECT 1 FROM documents WHERE id=d.reference AND revision=d.revision)))
            """,
            id
        ) == null)
            return id;
        writer.Write(
            () => writer.Exec(
                "UPDATE discovery_items SET state='expired',interest=NULL WHERE id=$0",
                id
            )
        );
        return null;
    }

    private Submission PrepareDiscovery(BrainRevision revision, string id)
    {
        JsonElement request = JsonSerializer.SerializeToElement(
            new
            {
                sessionId = revision.SessionId,
                workflow = revision.Workflow,
                workflowVersion = revision.Version,
                idempotencyKey = Guid.NewGuid().ToString("N"),
                input = new { value = id },
            }
        );
        long step = (long)writer.Scalar("SELECT step FROM discovery_items WHERE id=$0", id)!;
        return Submission.Parse(request, null, null, this, "local") with
        {
            BrainEvent = DiscoveryPrefix + id + (step == 0 ? "" : "/" + step),
        };
    }

    private void ClaimDiscovery(Submission input, string run)
    {
        string id = DiscoveryItem(input.BrainEvent!);
        if (!RequireBrain().Enabled || DiscoveryRevision()?.SessionId != input.SessionId
            || writer.Exec(
                """
                UPDATE discovery_items SET state='running',run=$0,attempts=attempts+1
                WHERE id=$1 AND state IN ('pending','backlog') AND due<=unixepoch()
                    AND (SELECT paused FROM discovery_config)=0
                    AND NOT EXISTS(SELECT 1 FROM discovery_items WHERE state='running')
                    AND NOT EXISTS(SELECT 1 FROM brain_inbox WHERE state IN ('running','queued')
                        AND operating_held=0)
                """,
                run,
                id
            ) != 1)
            throw new ApiError(409, "brain_changed");
        writer.Exec(
            """
            UPDATE brain_inbox SET attempts=attempts+1
            WHERE event=(SELECT reference FROM discovery_items WHERE id=$1 AND reason='prediction');
            INSERT INTO discovery_runs VALUES($0,$1);
            INSERT INTO brain_inbox(event,thread,message,remember,created,state,run)
            VALUES($2,' discovery ',$1,0,$3,'discovering',$0)
            ON CONFLICT(event) DO UPDATE SET state='discovering',run=$0;
            INSERT INTO brain_origins VALUES($0,$2)
            """,
            run,
            id,
            input.BrainEvent,
            Now()
        );
    }

    private void ReconcileDiscovery(Run run)
    {
        if (!IsTerminal(run.State))
            return;
        string state = "failed";
        string? detail = run.Reason ?? run.State;
        long? wake = null;
        string? reference = writer.Scalar(
            "SELECT reference FROM discovery_items WHERE run=$0 AND reason='prediction'",
            run.RunId
        ) as string;
        BrainDisposition? verdict = null;
        if (run.State == "completed" && run.TypedResult.ValueKind == JsonValueKind.String)
        {
            try
            {
                // Recovery may inspect a valid disposition after its wake time.
                string completed = (string)writer.Scalar(
                    "SELECT updated FROM runs WHERE id=$0",
                    run.RunId
                )!;
                string output = run.TypedResult.GetString()!;
                BrainDisposition decision = BrainDisposition.Read(
                    output,
                    DateTimeOffset.Parse(completed, CultureInfo.InvariantCulture)
                );
                if (reference != null)
                    verdict = CheckVerdict(decision, reference, output);
                state = decision.State switch
                {
                    "handled" or "ignored" => "done",
                    "deferred" => "deferred",
                    _ => "failed",
                };
                detail = decision.Reason;
                wake = DiscoveryWake(decision.Wake);
            }
            catch (ApiError error)
            {
                detail = error.Message;
            }
        }
        if (run.State == "failed" && CapacityWait(run.RunId) is string reason)
        {
            state = "capacity";
            detail = reason;
        }
        if (run.State is "uncertain" or "interrupted")
            state = "uncertain";
        writer.Write(
            () =>
            {
                int changed = CompleteDiscovery(run.RunId, state, detail, wake);
                CloseExperiment(reference, state, verdict);
                return changed;
            }
        );
    }

    // Queue times use whole seconds. Never run a deferred continuation before its deadline.
    private static long? DiscoveryWake(string? deadline)
    {
        if (deadline == null)
            return null;
        DateTimeOffset at = DateTimeOffset.Parse(deadline, CultureInfo.InvariantCulture);
        long seconds = at.ToUnixTimeSeconds();
        return at.Ticks % TimeSpan.TicksPerSecond == 0 ? seconds : seconds + 1;
    }

    private string? CapacityWait(string root) => writer.Scalar(
        """
        SELECT r.reason FROM run_lineage l JOIN reasons r ON r.run=l.child
        WHERE l.ancestor=$0 AND r.reason IN ('discovery_request_limit','weekly_budget_exhausted')
        ORDER BY r.reason DESC LIMIT 1
        """,
        root
    ) as string;

    private int CompleteDiscovery(string run, string state, string? detail, long? wake)
    {
        if (state == "deferred")
            CheckOperatingLease(run);
        // Only a successful disposition releases a staged interest. Earlier releases stand.
        writer.Exec(
            """
            UPDATE brain_inbox SET state='considered' WHERE run=$0;
            UPDATE discovery_items SET state=CASE
                WHEN json_extract(interest,'$.priority')='dormant' THEN 'done'
                ELSE 'pending' END
                WHERE $1 IN ('done','deferred') AND state='staged'
                AND parent=(SELECT id FROM discovery_items WHERE run=$0);
            """,
            run,
            state
        );
        return writer.Exec(
            """
            UPDATE discovery_items SET state=CASE
                WHEN $1 IN ('deferred','capacity') THEN 'pending'
                WHEN $1='failed' AND failures<2
                AND NOT EXISTS(SELECT 1 FROM learning_receipts l JOIN brain_origins o
                    ON o.event=l.activation WHERE o.run=$0)
                AND NOT EXISTS(SELECT 1 FROM discovery_signals WHERE item=discovery_items.id)
                AND NOT EXISTS(SELECT 1 FROM relationship_changes WHERE item=discovery_items.id)
                AND NOT EXISTS(SELECT 1 FROM discovery_items c WHERE c.parent=discovery_items.id)
                THEN 'pending' ELSE $1 END,detail=$2,
                checkpoint=CASE WHEN $1='deferred' THEN $2 ELSE checkpoint END,
                step=step+($1 IN ('deferred','capacity')),
                failures=CASE WHEN $1='deferred' THEN 0 ELSE failures+($1='failed') END,
                due=CASE WHEN $1='deferred' THEN $3
                    WHEN $1='capacity' THEN $4
                    ELSE unixepoch()+(failures+1)*30 END
            WHERE run=$0
            """,
            run,
            state,
            detail,
            wake,
            detail == "weekly_budget_exhausted" ? WeeklyReset() : DiscoveryTime
        );
    }

    internal void FailDiscovery(string eventId, string reason) => writer.Write(
        () => writer.Exec(
            """
            UPDATE discovery_items SET state='failed',detail=$1
            WHERE id=$0 AND state IN ('pending','backlog')
            """,
            DiscoveryItem(eventId),
            reason
        )
    );
}
