using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class SqliteAccounting
{
    // Lifetime roots separate delegated work from synchronous calls, unlike BudgetRoot.
    internal bool AdmitOperating(string run)
    {
        if (Limits.Weekly is not { Operating: true } policy)
            return true;
        string root = writer.Scalar(
            "SELECT root FROM invocations WHERE child=$0",
            run
        ) as string ?? run;
        if (writer.Scalar("SELECT 1 FROM operating_admissions WHERE root=$0", root) != null)
            return true;
        string stimulus = writer.Scalar(
            """
            SELECT coalesce(
                (SELECT 'discovery:'||item FROM discovery_runs WHERE run=$0),
                (SELECT 'event:'||event FROM brain_origins WHERE run=$0))
            """,
            root
        ) as string ?? "run:" + root;
        long period = Period();
        if (!Admitted(stimulus) && !ReadBalance(period).AllowsNewWork(policy))
            return false;
        writer.Exec("INSERT INTO operating_admissions VALUES($0,$1,$2)", root, stimulus, period);
        return true;
    }

    internal bool Admitted(string stimulus) => writer.Scalar(
        "SELECT 1 FROM operating_admissions WHERE stimulus=$0 LIMIT 1",
        stimulus
    ) != null;

    internal bool OpenForNewWork() => Limits.Weekly is not { Operating: true } policy
        || ReadBalance(Period()).AllowsNewWork(policy);

    internal bool CanDiscover(string item) => Limits.Weekly is not { } policy
        || (ReadBalance(Period()).Ceiling(policy) == null
            && (Admitted("discovery:" + item) || OpenForNewWork()));

    private object HeldWork() => new
    {
        executions = writer.Scalar(
            """
            SELECT count(*) FROM operating_holds h JOIN runs r ON r.id=h.root
            WHERE released IS NULL AND r.state='queued'
            """
        ),
        stimuli = writer.Scalar(
            "SELECT count(*) FROM brain_inbox WHERE state='queued' AND reason=$0",
            RunStore.HeldReason
        ),
        reviewsAtRisk = writer.Scalar(
            $"""
            SELECT count(*) FROM brain_inbox WHERE state='queued'
                AND (event LIKE ' review %' OR event LIKE ' reconsider %')
                AND reason='{RunStore.HeldReason}'
            """
        ),
    };
}

public sealed partial class RunStore
{
    internal const string HeldReason = "operating_allowance_exhausted";

    private void RefreshStimuli(BrainConfig config)
    {
        if (writer.Scalar(
            "SELECT 1 FROM brain_inbox WHERE state='queued' LIMIT 1"
        ) == null)
            return;
        bool hold = !accounting.OpenForNewWork() && NeedsInference(config.Active.Version, []);
        const string pending = $"""
            WHERE state='queued' AND (reason IS NOT $0 OR $0 IS NULL)
                AND ($0 IS NOT NULL OR reason='{HeldReason}')
                AND NOT EXISTS(SELECT 1 FROM operating_admissions
                    WHERE stimulus='event:'||brain_inbox.event)
            """;
        string? reason = hold ? HeldReason : null;
        if (writer.Scalar("SELECT 1 FROM brain_inbox " + pending + " LIMIT 1", reason) != null)
            writer.Write(() => writer.Exec("UPDATE brain_inbox SET reason=$0 " + pending, reason));
    }

    // Check active duplicates per authenticated grant before consuming its input allowance.
    private void CheckSource(BrainMessage message, string grant)
    {
        if (writer.Scalar(
            """
            SELECT 1 FROM brain_inbox WHERE thread=$0 AND message=$1
                AND state IN ('queued','running','deferred') LIMIT 1
            """,
            message.ConversationId,
            message.Text
        ) != null)
            throw new ApiError(429, "duplicate_pending_message");
        if (writer.Scalar(
            """
            SELECT 1 FROM brain_inbox WHERE state IN ('queued','running','deferred')
                AND instr(event,'@'||$0||' ')=1 LIMIT 1 OFFSET 15
            """,
            grant
        ) != null)
            throw new ApiError(429, "integration_backpressure");
    }

    private bool ReleaseExecution(Run run)
    {
        if (run.State != "queued")
            return true;
        if (Limits.Weekly is { Operating: true } && NeedsInference(run.WorkflowVersion, [])
            && !accounting.AdmitOperating(run.RunId))
        {
            writer.Exec("INSERT OR IGNORE INTO operating_holds(root) VALUES($0)", run.RunId);
            writer.Changed(run.RunId);
            return false;
        }
        writer.Exec(
            "UPDATE operating_holds SET released=$1 WHERE root=$0 AND released IS NULL",
            run.RunId,
            Now()
        );
        return true;
    }

    // Persist initial holds before the execution can age in an offline queue.
    private void QueueObjective(Run run)
    {
        if (!accounting.OpenForNewWork() && NeedsInference(run.WorkflowVersion, []))
            writer.Exec("INSERT INTO operating_holds(root) VALUES($0)", run.RunId);
    }

    private bool NeedsInference(string revision, HashSet<string> visited)
    {
        if (!visited.Add(revision))
            return false;
        foreach (WorkflowRow row in Catalog.DesignFor(revision)?.Rows ?? [])
        {
            if (row.IsAi)
                return true;
            if (row.Kind == "Delegate workflow")
                continue;
            foreach (string key in Bindings(row))
                if (Catalog.TryCallable(key, out CallableWorkflow? target)
                    && NeedsInference(target.Version, visited))
                    return true;
        }
        return false;
    }
}
