using System.Security.Cryptography;
using System.Text;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    // A provider refusal before dispatch is safe to reconsider. An ambiguous effect is not.
    private bool AwaitAllowance(BrainReceipt pending, Run run)
    {
        if (Ambiguous(run.RunId) || writer.Scalar(
            """
            SELECT 1 FROM run_lineage l JOIN reasons r ON r.run=l.child
            WHERE l.ancestor=$0 AND r.reason='weekly_budget_exhausted'
            """,
            run.RunId
        ) == null)
            return false;
        long reset = WeeklyReset();
        return writer.Write(
            () =>
            {
                writer.Exec(
                    "INSERT INTO budget_waits VALUES($0,$1,$2)",
                    run.RunId,
                    pending.EventId,
                    reset
                );
                return writer.Exec(
                    """
                    UPDATE brain_inbox SET state='deferred',reason='weekly_budget_exhausted',
                        attempts=attempts-1,wake=$1 WHERE run=$0 AND state='running'
                    """,
                    run.RunId,
                    DateTimeOffset.FromUnixTimeSeconds(reset).ToString("O")
                ) == 1;
            }
        );
    }

    internal object? BudgetProgress(BrainReceipt item)
    {
        lock (writer.Sync)
        {
            if (!IsOperatorEvent(item.EventId))
                return null;
            if (writer.Scalar(
                """
                SELECT b.run FROM brain_origins b JOIN runs r ON r.id=b.run
                WHERE b.event=$0 AND b.run IS NOT $1 AND (
                    EXISTS(SELECT 1 FROM budget_waits w WHERE w.run=b.run)
                    OR (r.state='completed' AND EXISTS(
                        SELECT 1 FROM operating_admissions o WHERE o.root=b.run)))
                ORDER BY EXISTS(SELECT 1 FROM local_calls WHERE run=b.run) DESC,
                    r.rowid DESC LIMIT 1
                """,
                item.EventId,
                item.RunId
            ) is not string run)
                return null;
            return RunEvidence(item.EventId, run, Math.Min(4096, EvidenceBudget));
        }
    }

    /// <summary>Prevents replay of the same completed command after a weekly wait.</summary>
    public string BeginCommand(string run, string command) => writer.Write(
        () =>
        {
            string digest = CommandDigest(command);
            if (writer.Scalar(
                """
                SELECT 1 FROM brain_origins b JOIN budget_waits w USING(event)
                JOIN run_lineage l ON l.ancestor=w.run JOIN local_calls c ON c.run=l.child
                JOIN command_digests d ON d.call=c.id
                WHERE b.run=$0 AND d.digest=$1 AND c.done=1
                """,
                writer.BudgetRoot(run),
                digest
            ) != null)
                throw new InvalidOperationException("command_already_completed");
            string call = AdmitLocalCall(run, BuiltInTools.Shell);
            writer.Exec(
                """
                UPDATE forecast_intentions SET matched=(digest=$1)
                WHERE id IN (SELECT id FROM forecast_links WHERE call=$0) AND matched IS NULL
                """,
                call,
                digest
            );
            if (Limits.Weekly != null)
                writer.Exec("INSERT INTO command_digests VALUES($0,$1)", call, digest);
            return call;
        }
    );

    private static string CommandDigest(string command) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(command)));
}
