using System.Security.Cryptography;
using System.Text;
using Orux.Core;
using static Orux.Application.Ledger.BrainInbox;

namespace Orux.Application.Ledger;

internal sealed partial class ProcedureAuthority(
    IBrainReader brainData,
    IGrantReader grantData,
    IQueryBus queries,
    ISessionStateReader sessionData,
    ITransactionPreview preview,
    IWorkflowStore workflowData,
    GrantAuthority Access,
    Catalog Catalog,
    Func<DecisionJournal> getJournal)
{
    private DecisionJournal Journal => getJournal();

    internal static string Fingerprint(string proposal) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(proposal)));

    // File replacement may precede the audit transaction. Let the library reconcile first.
    internal bool PublishingProcedure(string run) =>
        workflowData.IsPublishingProcedure(run);

    /// <inheritdoc />
    public bool ProcedureCommitted(string run) =>
        workflowData.IsProcedureCommitted(run);

    // Exercise the actual settlement rules without making contingent commitments visible.
    internal void ValidateProcedure(string run, string decision)
    {
        preview.Preview(() =>
            ApplyProcedure(run, decision));
    }

    private void ApplyProcedure(string run, string decision)
    {
        BrainReceipt pending =
            queries.Get<
                ActivationQuery,
                (BrainReceipt Item, BrainSettings Settings, bool External)>(
                    new ActivationQuery(run)).Require().Item;
        if (pending.RunId != run || !IsOperatorEvent(pending.EventId))
            throw new ApiError(403, "forbidden");
        Journal.SaveDecision(pending, decision);
        Journal.ApplyCommitments(pending, BrainDisposition.Read(decision));
    }

    // The publication journal and decision share the same writer lock and commit boundary.
    internal void StageProcedure(string run, string grant, DefinitionFile file)
    {
        if (workflowData.StageProcedure(
                run,
                file.Id,
                grant,
                file.Version) is not string decision)
            throw new ApiError(409, "decision_conflict");
        ValidateProcedure(run, decision);
    }

    internal void CommitProcedure(DefinitionFile file)
    {
        (string? Run, string? Decision) record = workflowData.CommitProcedure(
                                file.Id,
                                file.Version)
                                    .Select(row => (Run: row.Run, Decision: row.Decision))
                                        .SingleOrDefault();
        if (record.Run == null || record.Decision == null)
            return;
        ApplyProcedure(record.Run, record.Decision);
        workflowData.CommitDecision(record.Run);
    }
}
