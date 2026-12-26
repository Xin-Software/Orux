using System.Security.Cryptography;
using System.Text;
using Orux.Core;
using static Orux.Application.Ledger.BrainInbox;

namespace Orux.Application.Ledger;

internal sealed partial class ProcedureAuthority(
    LedgerSession writer,
    GrantAuthority Access,
    Catalog Catalog,
    IWorkflowDefinitions Definitions,
    Func<DecisionJournal> getJournal)
{
    private DecisionJournal Journal => getJournal();

    internal static string Fingerprint(string proposal) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(proposal)));

    // File replacement may precede the audit transaction. Let the library reconcile first.
    internal bool PublishingProcedure(string run) =>
        writer.Workflow.ProcedureDecisions.ReadPublishingProcedure(run) != null;

    internal bool ProcedureCommitted(string run) =>
        writer.Workflow.ProcedureDecisions.ReadProcedureCommitted(run) != null;

    // Exercise the actual settlement rules without making contingent commitments visible.
    internal void ValidateProcedure(string run, string decision)
    {
        writer.Storage.Preview(() =>
            ApplyProcedure(run, decision));
    }

    private void ApplyProcedure(string run, string decision)
    {
        BrainReceipt pending =
            writer.Queries.Get<
                ActivationQuery,
                (BrainReceipt Item, BrainSettings Settings, bool External)>(
                    new ActivationQuery(run)).Value.Item;
        if (pending.RunId != run || !IsOperatorEvent(pending.EventId))
            throw new ApiError(403, "forbidden");
        Journal.SaveDecision(pending, decision);
        Journal.ApplyCommitments(pending, BrainDisposition.Read(decision));
    }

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
