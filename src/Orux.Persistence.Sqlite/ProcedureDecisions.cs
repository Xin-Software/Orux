using System.Security.Cryptography;
using System.Text;
using Orux.Core;
using static Orux.Persistence.Sqlite.BrainInbox;

namespace Orux.Persistence.Sqlite;

internal sealed partial class ProcedureCommands(
    SqliteWriteContext writer,
    GrantCommands Access,
    Catalog Catalog,
    IWorkflowDefinitions Definitions,
    ActivationQueries Activation,
    Func<DecisionJournal> getJournal)
{
    private DecisionJournal Journal => getJournal();

    private static string Fingerprint(string proposal) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(proposal)));

    // File replacement may precede the audit transaction. Let the library reconcile first.
    internal bool PublishingProcedure(string run) =>
        writer.Workflow.ProcedureDecisions.ReadPublishingProcedure(run) != null;

    internal bool ProcedureCommitted(string run) =>
        writer.Workflow.ProcedureDecisions.ReadProcedureCommitted(run) != null;

    internal bool PublishedProcedure(string run, string proposal)
    {
        lock (writer.Sync)
        {
            if (!ProcedureCommitted(run))
                return false;
            if (writer.Workflow.ProcedureDecisions.GetFingerprintByRun(run) as string
                != Fingerprint(proposal))
                throw new ApiError(409, "decision_conflict");
            return true;
        }
    }

    // Exercise the actual settlement rules without making contingent commitments visible.
    private void ValidateProcedure(string run, string decision)
    {
        writer.Execute("SAVEPOINT validate_procedure");
        ApplyProcedure(run, decision);
        writer.Execute("ROLLBACK TO validate_procedure; RELEASE validate_procedure");
    }

    private void ApplyProcedure(string run, string decision)
    {
        BrainReceipt pending = Activation.Activation(run).Item;
        if (pending.RunId != run || !IsOperatorEvent(pending.EventId))
            throw new ApiError(403, "forbidden");
        Journal.SaveDecision(pending, decision);
        Journal.ApplyCommitments(pending, BrainDisposition.Read(decision));
    }

    internal void PrepareProcedure(
        string run,
        string id,
        string grant,
        string proposal,
        string decision) => writer.Write(
            () =>
        {
            ValidateProcedure(run, decision);
            if (writer.Workflow.ProcedureDecisions.InsertPrepareProcedure(
                    run,
                    id,
                    grant,
                    Fingerprint(proposal),
                    decision) != 1)
                throw new ApiError(409, "decision_conflict");
            return true;
        });

    // The publication journal and decision share the same writer lock and commit boundary.
    internal void StageProcedure(string run, string grant, DefinitionFile file)
    {
        if (writer.Workflow.ProcedureDecisions.ReadStageProcedure(
                run,
                file.Id,
                grant,
                file.Version) is not string decision)
            throw new ApiError(409, "decision_conflict");
        ValidateProcedure(run, decision);
    }

    internal void CommitProcedure(DefinitionFile file)
    {
        (string? Run, string? Decision) record = writer.Workflow.ProcedureDecisions.CommitProcedure(
                                file.Id,
                                file.Version)
                                    .Select(row => (Run: row.Run, Decision: row.Decision))
                                        .SingleOrDefault();
        if (record.Run == null || record.Decision == null)
            return;
        ApplyProcedure(record.Run, record.Decision);
        writer.Workflow.ProcedureDecisions.UpdateCommitProcedure(record.Run);
    }
}
