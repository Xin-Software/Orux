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
                    SELECT 1 FROM brain_inbox WHERE state IN ('queued','running'))
                """
            ) is not long limit || Config() is not { Enabled: true })
                return null;
            string? id = EligibleOpportunity();
            if (id == null || !DiscoveryBudgetAvailable((int)limit)
                || BlockingRun("local", revision.SessionId) != null)
                return null;
            try
            {
                return PrepareDiscovery(revision, id);
            }
            catch (ApiError error)
            {
                FailDiscovery(DiscoveryPrefix + id, error.Message);
                return null;
            }
        }
    }

    private string? EligibleOpportunity()
    {
        string? id = writer.Scalar(
            """
            SELECT d.id FROM discovery_items d
            JOIN brain_inbox b ON b.event=d.origin
            WHERE d.state='pending' AND d.due<=unixepoch()
                AND b.state NOT IN ('queued','running','deferred')
                AND (d.parent IS NULL OR EXISTS(
                    SELECT 1 FROM discovery_items p WHERE p.id=d.parent AND p.state='done'))
            ORDER BY due,d.rowid LIMIT 1
            """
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
        return Submission.Parse(request, null, null, this, "local") with
        {
            BrainEvent = DiscoveryPrefix + id,
        };
    }

    private void ClaimDiscovery(Submission input, string run)
    {
        string id = input.BrainEvent![DiscoveryPrefix.Length..];
        if (!RequireBrain().Enabled || DiscoveryRevision()?.SessionId != input.SessionId
            || writer.Exec(
                """
                UPDATE discovery_items SET state='running',run=$0,attempts=attempts+1
                WHERE id=$1 AND state='pending' AND due<=unixepoch()
                    AND (SELECT paused FROM discovery_config)=0
                    AND NOT EXISTS(SELECT 1 FROM discovery_items WHERE state='running')
                    AND NOT EXISTS(SELECT 1 FROM brain_inbox WHERE state IN ('running','queued'))
                """,
                run,
                id
            ) != 1)
            throw new ApiError(409, "brain_changed");
        writer.Exec(
            """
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
        string? wake = null;
        if (run.State == "completed" && run.TypedResult.ValueKind == JsonValueKind.String)
        {
            try
            {
                BrainDisposition decision = BrainDisposition.Read(run.TypedResult.GetString()!);
                state = decision.State switch
                {
                    "handled" or "ignored" => "done",
                    "deferred" => "deferred",
                    _ => "failed",
                };
                detail = decision.Reason;
                wake = decision.Wake;
            }
            catch (ApiError error)
            {
                detail = error.Message;
            }
        }
        if (run.State is "uncertain" or "interrupted")
            state = "uncertain";
        writer.Write(() => CompleteDiscovery(run.RunId, state, detail, wake));
    }

    private int CompleteDiscovery(string run, string state, string? detail, string? wake)
    {
        // Do not replay completed learning, signals or follow-ups after a provider failure.
        return writer.Exec(
            """
            UPDATE brain_inbox SET state='considered' WHERE run=$0;
            UPDATE discovery_items SET state='discarded',interest=NULL
                WHERE $1!='done' AND parent=(SELECT id FROM discovery_items WHERE run=$0);
            UPDATE discovery_items SET state=CASE
                WHEN $1='deferred' AND attempts>=3 THEN 'failed'
                WHEN $1 IN ('failed','deferred') AND attempts<3
                AND NOT EXISTS(SELECT 1 FROM learning_receipts WHERE activation=' discovery '||id)
                AND NOT EXISTS(SELECT 1 FROM discovery_signals WHERE item=discovery_items.id)
                AND NOT EXISTS(SELECT 1 FROM discovery_items c WHERE c.parent=discovery_items.id)
                THEN 'pending' WHEN $1='deferred' THEN 'failed' ELSE $1 END,detail=$2,
                due=max(unixepoch()+attempts*30,coalesce(unixepoch($3),0))
            WHERE run=$0
            """,
            run,
            state,
            detail,
            wake
        );
    }

    internal void FailDiscovery(string eventId, string reason) => writer.Write(
        () => writer.Exec(
            """
            UPDATE discovery_items SET state='failed',detail=$1
            WHERE id=$0 AND state='pending'
            """,
            eventId[DiscoveryPrefix.Length..],
            reason
        )
    );
}
