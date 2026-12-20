using System.Security.Cryptography;
using System.Text;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    private static string Fingerprint(string proposal) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(proposal)));

    // File replacement may precede the audit transaction. Let the library reconcile first.
    private bool PublishingProcedure(string run) =>
        writer.Scalar(
            """
            SELECT 1 FROM procedure_decisions
            WHERE run=$0 AND version IS NOT NULL AND decision IS NOT NULL
            """,
            run
        ) != null;

    private bool ProcedureCommitted(string run) =>
        writer.Scalar(
            "SELECT 1 FROM procedure_decisions WHERE run=$0 AND decision IS NULL",
            run
        ) != null;

    internal bool PublishedProcedure(string run, string proposal)
    {
        lock (writer.Sync)
        {
            if (!ProcedureCommitted(run))
                return false;
            if (writer.Scalar(
                "SELECT fingerprint FROM procedure_decisions WHERE run=$0",
                run
            ) as string != Fingerprint(proposal))
                throw new ApiError(409, "decision_conflict");
            return true;
        }
    }

    // Exercise the actual settlement rules without making contingent commitments visible.
    private void ValidateProcedure(string run, string decision)
    {
        writer.Exec("SAVEPOINT validate_procedure");
        ApplyProcedure(run, decision);
        writer.Exec("ROLLBACK TO validate_procedure; RELEASE validate_procedure");
    }

    private void ApplyProcedure(string run, string decision)
    {
        BrainReceipt pending = Activation(run).Item;
        if (pending.RunId != run || !IsOperatorEvent(pending.EventId))
            throw new ApiError(403, "forbidden");
        SaveDecision(pending, decision);
        ApplyCommitments(pending, BrainDisposition.Read(decision));
    }

    internal void PrepareProcedure(
        string run,
        string id,
        string grant,
        string proposal,
        string decision
    ) => writer.Write(
        () =>
        {
            ValidateProcedure(run, decision);
            if (writer.Exec(
                """
                INSERT INTO procedure_decisions(run,workflow,grant_id,fingerprint,decision)
                VALUES($0,$1,$2,$3,$4) ON CONFLICT(run) DO UPDATE SET decision=$4
                WHERE version IS NULL AND fingerprint=$3 AND grant_id=$2 AND workflow=$1
                """,
                run,
                id,
                grant,
                Fingerprint(proposal),
                decision
            ) != 1)
                throw new ApiError(409, "decision_conflict");
            return true;
        }
    );

    // The publication journal and decision share the same writer lock and commit boundary.
    private void StageProcedure(string run, string grant, DefinitionFile file)
    {
        if (writer.Scalar(
            """
            UPDATE procedure_decisions SET version=$3
            WHERE run=$0 AND workflow=$1 AND grant_id=$2 AND version IS NULL
            RETURNING decision
            """,
            run,
            file.Id,
            grant,
            file.Version
        ) is not string decision)
            throw new ApiError(409, "decision_conflict");
        ValidateProcedure(run, decision);
    }

    private void CommitProcedure(DefinitionFile file)
    {
        (string? Run, string? Decision) record = writer.Rows(
            """
            SELECT run,decision FROM procedure_decisions
            WHERE workflow=$0 AND version=$1 AND decision IS NOT NULL
            """,
            row => (Run: row.GetString(0), Decision: row.GetString(1)),
            file.Id,
            file.Version
        ).SingleOrDefault();
        if (record.Run == null || record.Decision == null)
            return;
        ApplyProcedure(record.Run, record.Decision);
        writer.Exec("UPDATE procedure_decisions SET decision=NULL WHERE run=$0", record.Run);
    }
}
