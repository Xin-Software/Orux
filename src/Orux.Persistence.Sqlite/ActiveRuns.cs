using Orux.Core;

namespace Orux.Persistence.Sqlite;

/// <summary>Persists workflow runs and their execution state in SQLite.</summary>
public sealed partial class RunStore
{
    /// <summary>Returns the remaining execution time under the root run's age limit.</summary>
    public TimeSpan RemainingAge(Run run)
    {
        lock (writer.Sync)
        {
            string created = writer.Scalar(
                """
                SELECT coalesce(h.released,r.created) FROM runs r
                LEFT JOIN operating_holds h ON h.root=r.id
                WHERE r.id=coalesce((SELECT root FROM invocations WHERE child=$0),$0)
                """,
                run.RunId
            ) as string ?? run.CreatedAt;
            return DateTimeOffset.Parse(created).AddSeconds(Limits.RunAgeSeconds) -
                DateTimeOffset.UtcNow;
        }
    }

    /// <summary>Checks whether the run is in the cancelling state.</summary>
    public bool IsCancelling(string run)
    {
        lock (writer.Sync)
            return writer.Scalar("SELECT state FROM runs WHERE id=$0", run) as string ==
                "cancelling";
    }

    /// <summary>Checks for unsettled effects associated with a run operation.</summary>
    public bool OperationUncertain(string run, string visit)
    {
        lock (writer.Sync)
        {
            if (PendingDelegation(run))
                return true;
            return writer.Scalar("SELECT 1 FROM local_intents WHERE run=$0 AND done=0", run)
                    != null ||
                writer.Scalar(
                    "SELECT 1 FROM local_calls WHERE run=$0 AND (visit=$1 OR visit IS NULL) " +
                    "AND done=0 AND (intent=1 OR id IN " +
                    "(SELECT call FROM tool_approvals WHERE call IS NOT NULL))",
                    run,
                    visit
                ) != null ||
                writer.Scalar(
                    "SELECT 1 FROM attempts a WHERE a.run=$0 AND " +
                    "(a.visit=$1 OR a.visit IS NULL) AND a.state<>'settled'",
                    run,
                    visit
                ) != null ||
                HasUnsettledChildren(run, visit);
        }
    }

    /// <summary>Checks whether the run or a descendant has an uncertain outcome.</summary>
    public bool Ambiguous(string run)
    {
        lock (writer.Sync)
            return HasOpenAttempt(run) || AmbiguousEffects(run);
    }

    private bool AmbiguousEffects(string run) =>
        PendingDelegation(run) || LocalUncertain(run) ||
        writer.Scalar(
            "SELECT 1 FROM run_tree JOIN runs ON id=child " +
            "WHERE ancestor=$0 AND child!=$0 " +
            "AND state IN ('uncertain','interrupted')",
            run
        ) != null;

    private bool PendingDelegation(string run) =>
        HasExternalIntent(run) && !HasDelegatedResult(run);
}
